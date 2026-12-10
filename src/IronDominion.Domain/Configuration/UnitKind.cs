namespace IronDominion.Domain;

public enum UnitKind
{
    InfantrySquad,
    Tank,
    EngineerSquad,
    ReconHelicopter,
    AntiTankSquad,
    MobileAirDefense,
    SupplyTruck,
    ConstructionBulldozer
}

public static class UnitCapabilities
{
    public static bool IsAirborne(this UnitKind kind) => kind == UnitKind.ReconHelicopter;
    public static bool IsArmoredVehicle(this UnitKind kind) => kind is UnitKind.Tank or UnitKind.MobileAirDefense or UnitKind.SupplyTruck or UnitKind.ConstructionBulldozer;
    public static bool CanAttack(this UnitKind kind) => kind is UnitKind.InfantrySquad or UnitKind.Tank or UnitKind.AntiTankSquad or UnitKind.MobileAirDefense;
    public static bool UsesCover(this UnitKind kind) => kind is UnitKind.InfantrySquad or UnitKind.EngineerSquad or UnitKind.AntiTankSquad;
}
