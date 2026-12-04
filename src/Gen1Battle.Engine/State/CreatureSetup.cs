using Gen1Battle.Data;

namespace Gen1Battle.State;

/// <summary>
/// Describes a party member when creating a battle. Species and moves are looked up by name in
/// <see cref="GameData"/>. Defaults: level 100, max DVs, max stat experience, full HP, max PP
/// (three PP Ups), no status.
/// </summary>
public sealed record CreatureSetup(string Species, params string[] Moves)
{
    public byte Level { get; init; } = 100;

    public DVs Dvs { get; init; } = DVs.Max;

    public Stats StatExp { get; init; } = Stats.MaxStatExp;

    /// <summary>Current HP; null for full.</summary>
    public ushort? Hp { get; init; }

    public byte Status { get; init; }

    /// <summary>PP per move slot; null for max PP.</summary>
    public IReadOnlyList<byte>? PP { get; init; }

    /// <summary>PP Ups used per move slot (0–3 each); null for three on every move.</summary>
    public IReadOnlyList<byte>? PPUps { get; init; }
}
