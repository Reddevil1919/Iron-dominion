namespace IronDominion.Simulation;

public static class DamageResolver
{
    public static int Resolve(int damage, decimal armor, decimal cover = 1, decimal falloff = 1) =>
        (int)Math.Min(int.MaxValue, Math.Round(damage * armor * cover * falloff, MidpointRounding.AwayFromZero));
}
