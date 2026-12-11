using Godot;
using IronDominion.Application;
using IronDominion.Domain;

namespace IronDominion.Game;

public partial class MatchMenu : Control
{
    private GameSession _session = null!;
    private PlayerId _localPlayer;
    private Control _overlay = null!;
    private Label _title = null!;
    private Label _detail = null!;
    private Button _pause = null!;
    private Button _resume = null!;
    private Button _restart = null!;
    private Button _save = null!;
    private Button _load = null!;
    private Action? _saveMatch;
    private Func<GameSession>? _loadMatch;
    private Func<bool>? _hasSave;
    private bool _restarting;
    private Action<float>? _setEffectsLevel;
    private Action<float>? _setAmbienceLevel;
    private SkirmishChoice? _currentChoice;
    private Func<SkirmishChoice, bool>? _hasScenarioSave;
    private Action<SkirmishChoice>? _selectScenario;
    private InterfaceSettings? _settings;
    private GraphicsSettings? _graphics;
    private SkirmishSetup? _setup;
    private Control? _pauseContent;
    private bool _showingSetup;
    private bool _editingHold;
    private Action<Key>? ChangeHoldBinding { get; set; }
    internal Func<bool>? CloseConstruction { get; set; }

    public void Initialize(GameSession session, PlayerId localPlayer)
    {
        _session = session;
        _localPlayer = localPlayer;
    }

    public void EnablePersistence(Action save, Func<GameSession> load, Func<bool> hasSave)
    {
        _saveMatch = save;
        _loadMatch = load;
        _hasSave = hasSave;
    }

    internal void EnableAudio(Action<float> setEffectsLevel, Action<float> setAmbienceLevel)
    {
        _setEffectsLevel = setEffectsLevel;
        _setAmbienceLevel = setAmbienceLevel;
    }

    internal void EnableSetup(SkirmishChoice choice, Func<SkirmishChoice, bool> hasSave,
        Action<SkirmishChoice> select, InterfaceSettings settings, GraphicsSettings graphics)
    {
        _currentChoice = choice;
        _hasScenarioSave = hasSave;
        _selectScenario = select;
        _settings = settings;
        _graphics = graphics;
    }

    internal void ResumeAtStartup() => Callable.From(LoadSavedMatch).CallDeferred();

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _pause = AddButton(this, "PauseButton", "Pause", TogglePause);
        _pause.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        _pause.OffsetLeft = -120f;
        _pause.OffsetRight = -24f;
        _pause.OffsetTop = 24f;
        _pause.OffsetBottom = 60f;

        _overlay = new Control { Name = "MatchOverlay", MouseFilter = MouseFilterEnum.Stop };
        AddChild(_overlay);
        _overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var shade = new ColorRect { Color = new Color("07111bc4"), MouseFilter = MouseFilterEnum.Ignore };
        _overlay.AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        _overlay.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var panel = HudStyle.Panel("MatchPanel", MouseFilterEnum.Stop);
        panel.CustomMinimumSize = new Vector2(336, 0);
        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 12);
        margin.AddThemeConstantOverride("margin_right", 12);
        margin.AddThemeConstantOverride("margin_top", 8);
        margin.AddThemeConstantOverride("margin_bottom", 8);
        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 10);
        center.AddChild(panel);
        panel.AddChild(margin);
        margin.AddChild(content);
        _pauseContent = content;

        _title = HudStyle.Label("MatchTitle", 32, HudStyle.Text);
        _detail = HudStyle.Label("MatchDetail", 15, HudStyle.Muted);
        _detail.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        content.AddChild(_title);
        content.AddChild(_detail);
        _resume = AddButton(content, "ResumeButton", "Resume", TogglePause);
        _save = AddButton(content, "SaveButton", "Save match", SavePausedMatch);
        _load = AddButton(content, "LoadButton", "Load saved match", LoadSavedMatch);
        if (_setEffectsLevel is not null && _setAmbienceLevel is not null)
        {
            AddVolumeSlider(content, "EffectsVolume", "Sound effects", _settings?.Effects ?? 1, value =>
            {
                _setEffectsLevel(value);
                _settings?.SetVolume(true, value);
            });
            AddVolumeSlider(content, "AmbienceVolume", "Ambience", _settings?.Ambience ?? 1, value =>
            {
                _setAmbienceLevel(value);
                _settings?.SetVolume(false, value);
            });
        }
        if (_settings is { } settings)
            AddSettings(content, settings);
        if (_graphics is { } graphics)
            AddGraphics(content, graphics);

        _restart = AddButton(content, "RestartButton", "Restart match", RequestRestart);
        if (_currentChoice is not null)
        {
            AddButton(content, "SkirmishSetupButton", "Match setup", OpenSetup);
            var pauseSetup = AddButton(this, "OpenMatchSetup", "Match setup", OpenSetup);
            pauseSetup.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
            pauseSetup.OffsetLeft = -408;
            pauseSetup.OffsetRight = -287;
            pauseSetup.OffsetTop = 24;
            pauseSetup.OffsetBottom = 60;
        }
        AddButton(content, "QuitButton", "Quit game", () => GetTree().Quit());
        if (_currentChoice is { } choice)
        {
            _setup = new SkirmishSetup(choice, _hasScenarioSave!, SelectScenario, CloseSetup);
            margin.AddChild(_setup.Panel);
            _setup.Panel.Hide();
        }
        _overlay.Hide();
    }

    public override void _Input(InputEvent inputEvent)
    {
        if (inputEvent is not InputEventKey { Pressed: true, Echo: false } key)
            return;
        if (_editingHold)
        {
            _editingHold = false;
            ChangeHoldBinding?.Invoke(key.Keycode);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (key.Keycode != Key.Escape)
            return;
        GetViewport().SetInputAsHandled();
        if (_showingSetup)
            CloseSetup();
        else if (CloseConstruction?.Invoke() != true)
            TogglePause();
    }

    public void ShowOutcome(MatchResult result)
    {
        var localVictory = result == MatchResult.PlayerOneWon && _localPlayer.Value == 1
            || result == MatchResult.PlayerTwoWon && _localPlayer.Value == 2;
        if (result == MatchResult.Draw)
            ShowOverlay("Draw", "Both headquarters fell on the same tick.", resumable: false, HudStyle.Amber);
        else if (localVictory)
            ShowOverlay("Victory", "The enemy headquarters was destroyed.", resumable: false, HudStyle.Green);
        else
            ShowOverlay("Defeat", "Your headquarters was destroyed.", resumable: false, HudStyle.Red);
    }

    private void TogglePause()
    {
        if (_session.World.Result != MatchResult.Running || _restarting)
            return;

        var paused = !_session.IsPaused;
        _session.SetPaused(paused);
        if (paused)
        {
            ShowOverlay("Paused", "", resumable: true, HudStyle.Text);
            return;
        }

        _resume.ReleaseFocus();
        _overlay.Hide();
        _pause.Show();
        GetNodeOrNull<Button>("OpenMatchSetup")?.Show();
        GetTree().Paused = false;
    }

    private void ShowOverlay(string title, string detail, bool resumable, Color color)
    {
        _title.Text = title;
        HudStyle.SetTextColor(_title, color);
        _detail.Text = detail;
        HudStyle.SetTextColor(_detail, HudStyle.Muted);
        _detail.Visible = detail.Length > 0;
        _resume.Visible = resumable;
        _save.Visible = resumable && _saveMatch is not null;
        _load.Visible = _loadMatch is not null;
        _load.Disabled = _hasSave?.Invoke() != true;
        _pause.Hide();
        GetNodeOrNull<Button>("OpenMatchSetup")?.Hide();
        _overlay.Show();
        (resumable ? _resume : _restart).GrabFocus();
        GetTree().Paused = true;
    }

    private void SavePausedMatch()
    {
        if (!_session.IsPaused || _saveMatch is null)
            return;

        try
        {
            _saveMatch();
            _load.Disabled = false;
            ShowStatus("Match saved.", HudStyle.Green);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ShowStatus($"Could not save the match. {exception.Message}", HudStyle.Red);
        }
    }

    private void LoadSavedMatch()
    {
        if (_loadMatch is null || _restarting)
            return;

        try
        {
            var loaded = _loadMatch();
            _session = loaded;
            if (loaded.World.Result == MatchResult.Running)
            {
                loaded.SetPaused(true);
                ShowOverlay("Paused", "Saved match loaded.", resumable: true, HudStyle.Text);
            }
            else
            {
                ShowOutcome(loaded.World.Result);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ShowStatus($"Could not load the match. {exception.Message}", HudStyle.Red);
        }
    }

    private void ShowStatus(string message, Color color)
    {
        _detail.Text = message;
        HudStyle.SetTextColor(_detail, color);
        _detail.Show();
    }

    private void OpenSetup()
    {
        if (_setup is null)
            return;
        if (_session.World.Result == MatchResult.Running && !_session.IsPaused)
            TogglePause();
        _showingSetup = true;
        _pauseContent?.Hide();
        _setup.RefreshResume();
        _setup.Panel.Show();
    }

    private void CloseSetup()
    {
        _showingSetup = false;
        _setup?.Panel.Hide();
        _pauseContent?.Show();
    }

    private void SelectScenario(SkirmishChoice choice)
    {
        if (_restarting)
            return;
        _selectScenario?.Invoke(choice);
        RequestRestart();
    }

    private void AddSettings(VBoxContainer content, InterfaceSettings settings)
    {
        var row = new HBoxContainer();
        content.AddChild(row);
        var scale = new OptionButton { Name = "InterfaceScale", TooltipText = "UI scale is capped to keep the battlefield controls in view." };
        var scales = new[] { 0.85f, 1f, 1.25f, 1.5f };
        foreach (var value in scales)
            scale.AddItem($"UI {value:P0}");
        scale.Select(Math.Max(0, Array.IndexOf(scales, settings.Scale)));
        scale.ItemSelected += index => settings.SetScale(scales[index]);
        row.AddChild(scale);

        var binding = new Button { Name = "HoldBinding", Text = $"Hold · {settings.Hold}" };
        HudStyle.StyleButton(binding);
        binding.Pressed += () =>
        {
            _editingHold = true;
            binding.Text = "Press a key";
            ChangeHoldBinding = key =>
            {
                if (settings.SetHold(key))
                    binding.Text = $"Hold · {settings.Hold}";
                else
                {
                    binding.Text = $"Hold · {settings.Hold}";
                    ShowStatus("That key is reserved or already bound.", HudStyle.Amber);
                }
            };
        };
        row.AddChild(binding);
    }

    private static void AddGraphics(VBoxContainer content, GraphicsSettings graphics)
    {
        var row = new HBoxContainer();
        content.AddChild(row);
        var preset = new OptionButton { Name = "GraphicsPreset", TooltipText =
            "Adjust shadows, detail, LOD and effects. For Forward+, relaunch with the Forward+ launcher on a supported GPU." };
        foreach (var level in Enum.GetValues<GraphicsPreset>())
            preset.AddItem($"Graphics · {level}");
        preset.Select((int)graphics.Preset);
        preset.ItemSelected += index => graphics.SetPreset((GraphicsPreset)index);
        row.AddChild(preset);

        AddToggle("Fullscreen", graphics.Fullscreen, graphics.SetFullscreen);
        AddToggle("VSync", graphics.VSync, graphics.SetVSync);

        void AddToggle(string name, bool enabled, Action<bool> update)
        {
            var toggle = new CheckBox { Name = name, Text = name, ButtonPressed = enabled };
            toggle.Toggled += enabled => update(enabled);
            row.AddChild(toggle);
        }
    }

    private void RequestRestart()
    {
        if (_restarting)
            return;

        _restarting = true;
        Callable.From(RestartScene).CallDeferred();
    }

    private void RestartScene()
    {
        var tree = GetTree();
        var result = tree.ReloadCurrentScene();
        if (result == Error.Ok)
        {
            tree.Paused = false;
        }
        else
        {
            _restarting = false;
            _detail.Text = "Could not restart the match.";
            _detail.Show();
            GD.PushError($"Could not reload the battlefield ({result}).");
        }
    }

    private static void AddVolumeSlider(VBoxContainer parent, string name, string title, float initialValue, Action<float> updateLevel)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        parent.AddChild(row);
        var label = HudStyle.Label(name + "Label", 15, HudStyle.Text);
        label.Text = title;
        label.CustomMinimumSize = new Vector2(112f, 0f);
        row.AddChild(label);
        var slider = new HSlider
        {
            Name = name,
            TooltipText = title,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MinValue = 0,
            MaxValue = 100,
            Step = 1,
            Value = initialValue * 100
        };
        slider.ValueChanged += value => updateLevel((float)(value / 100));
        row.AddChild(slider);
    }

    private static Button AddButton(Node parent, string name, string text, Action command)
    {
        var button = new Button { Name = name, Text = text, CustomMinimumSize = new Vector2(0, 36) };
        HudStyle.StyleButton(button);
        button.Pressed += command;
        parent.AddChild(button);
        return button;
    }
}
