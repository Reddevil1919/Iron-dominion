using Godot;
using IronDominion.Domain;

namespace IronDominion.Game;

/// <summary>Shared chrome and original icon atlas entries for the command interface.</summary>
internal sealed partial class CommandHud : Control
{
    private static readonly Dictionary<string, Texture2D> Textures = new();

    public static Texture2D Icon(string name)
    {
        if (!Textures.TryGetValue(name, out var texture))
        {
            texture = GD.Load<Texture2D>($"res://Assets/Command/{name}.svg");
            Textures.Add(name, texture);
        }
        return texture;
    }

    public static string Unit(UnitKind kind) => kind switch
    {
        UnitKind.Tank or UnitKind.MobileAirDefense => "armor",
        UnitKind.ConstructionBulldozer or UnitKind.SupplyTruck => "truck",
        UnitKind.ReconHelicopter => "air",
        _ => "rifle"
    };

    public static string Building(BuildingKind kind) => kind switch
    {
        BuildingKind.Headquarters => "hq",
        BuildingKind.Barracks => "barracks",
        BuildingKind.TankFactory => "factory",
        BuildingKind.Airport => "air",
        BuildingKind.ResearchCenter => "research",
        BuildingKind.PowerPlant => "power",
        _ => "depot"
    };

    public static void Arm(Button button, string icon, int size = 18)
    {
        button.Icon = Icon(icon);
        button.ExpandIcon = true;
        button.AddThemeConstantOverride("icon_max_width", size);
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Resized += QueueRedraw;
    }

    public override void _Draw()
    {
        var width = Size.X;
        var height = Size.Y;
        if (width < 4 || height < 70)
            return;
        DrawRect(new Rect2(0, 0, width, 62), new Color("191c19f7"));
        DrawLine(new Vector2(0, 61), new Vector2(width, 61), new Color("74674e"), 2);
        DrawRect(new Rect2(0, 0, 5, 62), new Color("af9362"));

        var top = height - 67;
        var bevel = Math.Min(22, width * 0.04f);
        var left = Math.Min(255, width * 0.34f);
        var right = width - Math.Min(322, width * 0.34f);
        var fill = new Color("191c19fa");
        DrawRect(new Rect2(0, top + 19, width, 48), fill);
        DrawRect(new Rect2(0, top, left, 19), fill);
        DrawRect(new Rect2(right, top, width - right, 19), fill);
        DrawColoredPolygon([new(left, top), new(left + bevel, top + 19), new(left, top + 19)], fill);
        DrawColoredPolygon([new(right, top), new(right, top + 19), new(right - bevel, top + 19)], fill);
        DrawPolyline([new(0, top), new(left, top), new(left + bevel, top + 19),
            new(right - bevel, top + 19), new(right, top), new(width, top)], new Color("857454"), 2, true);
        for (var x = 8; x < width - 16; x += 24)
            DrawLine(new Vector2(x, height - 5), new Vector2(x + 10, height - 5), new Color("343d32"), 2);
    }
}
