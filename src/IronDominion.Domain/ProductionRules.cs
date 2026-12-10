namespace IronDominion.Domain;

public static class ProductionRules
{
    public const int ManagedQueueCapacity = 8;
    public const float ExitClearance = 9.5f;

    public static bool IsInsideExit(SimVector exit, SimVector position)
    {
        var x = exit.X - position.X;
        var z = exit.Z - position.Z;
        return x * x + z * z < ExitClearance * ExitClearance;
    }
}
