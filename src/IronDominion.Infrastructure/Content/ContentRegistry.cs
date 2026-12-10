using System.Collections.Frozen;
using System.Collections.Immutable;
using IronDominion.Domain;

namespace IronDominion.Infrastructure.Content;

public sealed class ContentRegistry
{
    private readonly ContentDocument _document;

    internal ContentRegistry(ContentDocument document, string fingerprint)
    {
        _document = document;
        Fingerprint = fingerprint;
        UnitsById = Units.ToFrozenDictionary(unit => unit.Id, StringComparer.Ordinal);
        BuildingsById = Buildings.ToFrozenDictionary(building => building.Id, StringComparer.Ordinal);
        FactionsById = Factions.ToFrozenDictionary(faction => faction.Id, StringComparer.Ordinal);
        WeaponsById = Weapons.ToFrozenDictionary(weapon => weapon.Id, StringComparer.Ordinal);
        TechnologiesById = Technologies.ToFrozenDictionary(technology => technology.Id, StringComparer.Ordinal);
    }

    public ImmutableArray<ArmorDefinition> Armors => _document.Armors.IsDefault ? [] : _document.Armors;

    public int SchemaVersion => _document.SchemaVersion;
    public string Fingerprint { get; }
    public MatchRules Rules => _document.Rules;
    public ImmutableArray<UnitContent> Units => _document.Units;
    public ImmutableArray<BuildingContent> Buildings => _document.Buildings;
    public ImmutableArray<FactionContent> Factions => _document.Factions;
    public ImmutableArray<WeaponContent> Weapons => _document.Weapons;
    public ImmutableArray<TechnologyContent> Technologies => _document.Technologies;
    public FrozenDictionary<string, UnitContent> UnitsById { get; }
    public FrozenDictionary<string, BuildingContent> BuildingsById { get; }
    public FrozenDictionary<string, FactionContent> FactionsById { get; }
    public FrozenDictionary<string, WeaponContent> WeaponsById { get; }
    public FrozenDictionary<string, TechnologyContent> TechnologiesById { get; }
}
