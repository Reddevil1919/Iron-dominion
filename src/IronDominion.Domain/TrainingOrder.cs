namespace IronDominion.Domain;

public sealed record TrainingOrder(UnitKind Kind, int RemainingTicks,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    int HalfProgress = 0);
