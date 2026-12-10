using System.Text.Json.Serialization;

namespace IronDominion.Domain;

public sealed record CommandResult(bool Accepted, string? RejectionCode,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] FormationPlan? Formation = null);
