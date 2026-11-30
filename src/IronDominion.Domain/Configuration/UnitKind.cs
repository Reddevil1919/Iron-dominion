namespace IronDominion.Domain;

public enum UnitKind
{
    InfantrySquad,
    Tank,
    EngineerSquad,
    ReconHelicopter
}

public static class UnitCapabilities
{
    public static bool IsAirborne(this UnitKind kind) => kind == UnitKind.ReconHelicopter;
    public static bool CanAttack(this UnitKind kind) => kind is UnitKind.InfantrySquad or UnitKind.Tank;
    public static bool UsesCover(this UnitKind kind) => kind is UnitKind.InfantrySquad or UnitKind.EngineerSquad;
}
