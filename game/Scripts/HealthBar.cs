using Godot;

namespace IronDominion.Game;

internal sealed class HealthBar
{
    private const int Width = 48;
    private const int Height = 5;
    private static readonly Color TrackColor = new("172331");

    private readonly int _maxHp;
    private readonly Image _image;
    private readonly ImageTexture _texture;
    private int _lastHp = -1;

    public HealthBar(Node3D actor, int maxHp, float height, float pixelSize)
    {
        _maxHp = maxHp;
        _image = Image.CreateEmpty(Width, Height, false, Image.Format.Rgba8);
        _texture = ImageTexture.CreateFromImage(_image);

        actor.AddChild(new Sprite3D
        {
            Name = "HealthBar",
            Position = Vector3.Up * height,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            Texture = _texture,
            PixelSize = pixelSize,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest
        });

        SetHitPoints(maxHp);
    }

    internal double Remaining => Math.Clamp((double)_lastHp / _maxHp, 0, 1);

    public void SetHitPoints(int hitPoints)
    {
        if (_lastHp == hitPoints)
            return;

        _lastHp = hitPoints;
        _image.Fill(TrackColor);
        var remaining = Remaining;
        var fill = (int)Math.Ceiling((Width - 4) * remaining);
        if (fill > 0)
            _image.FillRect(new Rect2I(2, 1, fill, Height - 2), HudStyle.HealthColor(remaining));

        _texture.Update(_image);
    }
}
