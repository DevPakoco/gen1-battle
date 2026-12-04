namespace Gen1Battle.State;

/// <summary>Stat stages, each −6 to +6.</summary>
public record struct Boosts(sbyte Attack, sbyte Defense, sbyte Speed, sbyte Special, sbyte Accuracy, sbyte Evasion);
