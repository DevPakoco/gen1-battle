using Gen1Battle.Data;

namespace Gen1Battle.State;

/// <summary>A party member's stored data: what persists across switches.</summary>
public sealed class Creature
{
    public Creature(SpeciesData species, byte level, Stats stats, MoveSlot[] moves, ushort hp, byte status)
    {
        if (moves.Length != 4)
        {
            throw new ArgumentException("A creature has exactly four move slots.", nameof(moves));
        }

        Species = species;
        Level = level;
        Stats = stats;
        Moves = moves;
        Hp = hp;
        Status = status;
    }

    public SpeciesData Species { get; }

    public byte Level { get; }

    /// <summary>
    /// Unmodified stats; <see cref="Stats.Hp"/> is max HP. Settable so tests and tools can build a
    /// creature the stat formula cannot reach (pkmn's tests set max HP 3 for a "free" Substitute).
    /// </summary>
    public Stats Stats { get; set; }

    /// <summary>Four slots; empty slots come last.</summary>
    public MoveSlot[] Moves { get; }

    /// <summary>PP Ups used on each move slot (0–3). They raise the PP that items can restore.</summary>
    public byte[] PPUps { get; init; } = [3, 3, 3, 3];

    public ushort Hp { get; set; }

    /// <summary>See <see cref="State.Status"/>.</summary>
    public byte Status { get; set; }

    public bool IsFainted => Hp == 0;

    public Creature Clone() => new(Species, Level, Stats, (MoveSlot[])Moves.Clone(), Hp, Status) { PPUps = (byte[])PPUps.Clone() };
}
