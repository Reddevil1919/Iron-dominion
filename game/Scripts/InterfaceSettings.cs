using Godot;

namespace IronDominion.Game;

internal sealed class InterfaceSettings(Window window)
{
    private const string Path = "user://interface.cfg";
    private float _scale = 1;
    private Key _hold = Key.H;

    internal float Scale => _scale;
    internal Key Hold => _hold;
    internal float Effects { get; private set; } = 1;
    internal float Ambience { get; private set; } = 1;

    internal void Restore()
    {
        using var settings = new ConfigFile();
        if (settings.Load(Path) == Error.Ok)
        {
            _scale = ReadFloat(settings, "scale", 0.85f, 1.5f);
            Effects = ReadFloat(settings, "effects", 0, 1);
            Ambience = ReadFloat(settings, "ambience", 0, 1);
            var key = (Key)settings.GetValue("interface", "hold", (long)Key.H).AsInt64();
            if (CanBindHold(key) && !Conflicts(key))
                _hold = key;
        }
        Apply();
        ApplyBinding();
    }

    internal void Apply()
    {
        var usable = Math.Max(0.85f, Math.Min(window.Size.X / 960f, window.Size.Y / 540f));
        var scale = Math.Min(_scale, usable);
        if (Mathf.IsEqualApprox(scale, 1))
        {
            window.ContentScaleMode = Window.ContentScaleModeEnum.Disabled;
            window.ContentScaleFactor = 1;
            return;
        }
        if (window.ContentScaleSize != window.Size)
            window.ContentScaleSize = window.Size;
        window.ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems;
        window.ContentScaleFactor = scale;
    }

    private void ApplyBinding()
    {
        InputMap.ActionEraseEvents("order_hold_position");
        using var binding = new InputEventKey { Keycode = _hold };
        InputMap.ActionAddEvent("order_hold_position", binding);
    }

    internal void SetScale(float scale)
    {
        _scale = scale;
        Apply();
        Save();
    }

    internal bool SetHold(Key key)
    {
        if (!CanBindHold(key) || Conflicts(key))
            return false;
        _hold = key;
        ApplyBinding();
        Save();
        return true;
    }

    internal void SetVolume(bool effects, float level)
    {
        if (effects)
            Effects = level;
        else
            Ambience = level;
        Save();
    }

    private void Save()
    {
        using var settings = new ConfigFile();
        settings.SetValue("interface", "scale", _scale);
        settings.SetValue("interface", "hold", (long)_hold);
        settings.SetValue("interface", "effects", Effects);
        settings.SetValue("interface", "ambience", Ambience);
        if (settings.Save(Path) != Error.Ok)
            GD.PushWarning("Could not save interface preferences.");
    }

    private static bool CanBindHold(Key key) => key is >= Key.A and <= Key.Z
        && key is not (Key.A or Key.B or Key.D or Key.R or Key.S or Key.W);

    private static bool Conflicts(Key key)
    {
        foreach (var action in InputMap.GetActions())
        {
            if (action == "order_hold_position" || action.ToString().StartsWith("ui_", StringComparison.Ordinal))
                continue;
            if (InputMap.ActionGetEvents(action).OfType<InputEventKey>().Any(binding =>
                binding.Keycode == key || binding.PhysicalKeycode == key))
                return true;
        }
        return false;
    }

    private static float ReadFloat(ConfigFile settings, string key, float minimum, float maximum)
    {
        var value = (float)settings.GetValue("interface", key, 1f).AsDouble();
        return float.IsFinite(value) ? Mathf.Clamp(value, minimum, maximum) : 1f;
    }
}
