using Godot;

namespace IronDominion.Game;

internal enum GraphicsPreset { Low, Medium, High }

internal readonly record struct GraphicsQuality(float ShadowDistance, int Detail, float Effects, float NearSize, float FarSize)
{
    public static GraphicsQuality For(GraphicsPreset preset) => preset switch
    {
        GraphicsPreset.Low => new(125, 0, 0.55f, 28, 56),
        GraphicsPreset.High => new(295, 2, 1, 68, 132),
        _ => new(215, 1, 0.8f, 46, 88)
    };

    public int Level(float viewSize) => viewSize < NearSize ? 0 : viewSize < FarSize ? 1 : 2;
}

internal sealed class GraphicsSettings(Window window, Action applyQuality)
{
    private const string Path = "user://graphics.cfg";

    public GraphicsPreset Preset { get; private set; } = GraphicsPreset.Medium;
    public bool Fullscreen { get; private set; }
    public bool VSync { get; private set; } = true;
    public GraphicsQuality Quality => GraphicsQuality.For(Preset);

    public void Restore(string[] args)
    {
        using var settings = new ConfigFile();
        if (settings.Load(Path) == Error.Ok)
        {
            var level = settings.GetValue("graphics", "preset", 1).AsInt32();
            Preset = level is >= 0 and <= 2 ? (GraphicsPreset)level : GraphicsPreset.Medium;
            Fullscreen = settings.GetValue("graphics", "fullscreen", false).AsBool();
            VSync = settings.GetValue("graphics", "vsync", true).AsBool();
        }

        var index = Array.IndexOf(args, "--graphics");
        if (index >= 0)
            Preset = index + 1 < args.Length ? args[index + 1] switch
            {
                "low" => GraphicsPreset.Low, "medium" => GraphicsPreset.Medium, "high" => GraphicsPreset.High,
                _ => throw new InvalidDataException("Use --graphics low, medium or high.")
            } : throw new InvalidDataException("Use --graphics low, medium or high.");

        // Native benchmark switches keep precedence over saved display settings.
        if (DisplayServer.GetName() != "headless" && !args.Contains("--benchmark"))
        {
            if (Fullscreen && !OS.GetCmdlineArgs().Contains("--resolution"))
                window.Mode = Window.ModeEnum.Fullscreen;
            if (!OS.GetCmdlineArgs().Contains("--disable-vsync"))
                DisplayServer.WindowSetVsyncMode(VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        }
    }

    public void SetPreset(GraphicsPreset preset)
    {
        Preset = preset;
        applyQuality();
        Save();
    }

    public void SetFullscreen(bool fullscreen)
    {
        Fullscreen = fullscreen;
        if (DisplayServer.GetName() != "headless")
            window.Mode = fullscreen ? Window.ModeEnum.Fullscreen : Window.ModeEnum.Windowed;
        Save();
    }

    public void SetVSync(bool enabled)
    {
        VSync = enabled;
        if (DisplayServer.GetName() != "headless")
            DisplayServer.WindowSetVsyncMode(enabled ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        Save();
    }

    private void Save()
    {
        using var settings = new ConfigFile();
        settings.SetValue("graphics", "preset", (int)Preset);
        settings.SetValue("graphics", "fullscreen", Fullscreen);
        settings.SetValue("graphics", "vsync", VSync);
        if (settings.Save(Path) != Error.Ok)
            GD.PushWarning("Could not save graphics preferences.");
    }
}
