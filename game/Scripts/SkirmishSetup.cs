using Godot;
using IronDominion.Infrastructure.Scenarios;

namespace IronDominion.Game;

internal sealed record SkirmishChoice(string Profile, string Scenario, bool Resume = false)
{
    internal static readonly SkirmishChoice[] Supported =
    [
        new("legacy", ScenarioLoader.DepotId), new("combat", ScenarioLoader.DepotId),
        new("legacy", ScenarioLoader.DesertId), new("combat", ScenarioLoader.DesertId),
        new("economy", ScenarioLoader.EconomicId)
    ];

    internal static string ScenarioName(string scenario) => scenario switch
    {
        ScenarioLoader.EconomicId => "Desert Supply",
        ScenarioLoader.DesertId => "Desert Outpost",
        _ => "Logistics Depot"
    };

    internal static string ProfileName(string profile) => profile switch
    {
        "economy" => "Active economy",
        "combat" => "Advanced combat and formations",
        _ => "Legacy"
    };
}

internal sealed class SkirmishSetup
{
    private readonly OptionButton _scenario = new() { Name = "ScenarioChoice" };
    private readonly OptionButton _profile = new() { Name = "ProfileChoice" };
    private readonly Button _resume = new() { Name = "ResumeScenarioSave", Text = "Resume saved match" };
    private readonly string[] _maps = SkirmishChoice.Supported.Select(choice => choice.Scenario).Distinct().ToArray();
    private readonly List<string> _profiles = [];
    private readonly Func<SkirmishChoice, bool> _hasSave;

    internal Control Panel { get; } = new VBoxContainer { Name = "SkirmishSetup" };

    internal SkirmishSetup(SkirmishChoice current, Func<SkirmishChoice, bool> hasSave, Action<SkirmishChoice> launch,
        Action back)
    {
        _hasSave = hasSave;
        foreach (var map in _maps)
            _scenario.AddItem(SkirmishChoice.ScenarioName(map));
        _scenario.Select(Math.Max(0, Array.IndexOf(_maps, current.Scenario)));
        _scenario.TooltipText = "Choose a battlefield.";
        _profile.TooltipText = "Rules available for this battlefield.";
        var start = new Button { Name = "StartScenario", Text = "Start match" };
        var cancel = new Button { Name = "BackFromSetup", Text = "Back" };
        foreach (var button in new Button[] { _scenario, _profile, start, _resume, cancel })
        {
            HudStyle.StyleButton(button);
            button.CustomMinimumSize = new Vector2(0, 30);
            Panel.AddChild(button);
        }
        _scenario.ItemSelected += _ => RefreshProfiles();
        _profile.ItemSelected += _ => RefreshResume();
        start.Pressed += () => launch(Choice());
        _resume.Pressed += () => launch(Choice() with { Resume = true });
        cancel.Pressed += back;
        RefreshProfiles(current.Profile);
    }

    private SkirmishChoice Choice() => new(_profiles[_profile.Selected], _maps[_scenario.Selected]);

    private void RefreshProfiles(string? preferred = null)
    {
        _profiles.Clear();
        _profile.Clear();
        foreach (var choice in SkirmishChoice.Supported.Where(choice => choice.Scenario == _maps[_scenario.Selected]))
        {
            _profiles.Add(choice.Profile);
            _profile.AddItem(SkirmishChoice.ProfileName(choice.Profile));
        }
        _profile.Select(Math.Max(0, _profiles.IndexOf(preferred ?? "")));
        RefreshResume();
    }

    internal void RefreshResume() => _resume.Disabled = !_hasSave(Choice());
}
