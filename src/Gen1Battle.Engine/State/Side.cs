namespace Gen1Battle.State;

/// <summary>What the cartridge remembers about a player's last move, used to detect desyncs.</summary>
public record struct MoveDetails(byte Index, bool Counterable);

/// <summary>One player's side of the battle.</summary>
public sealed class Side
{
    /// <summary>Move id meaning "this player skipped the turn because the foe is trapping it".</summary>
    public const byte SkipTurnMove = 255;

    public Side(IReadOnlyList<Creature> party, ItemSlot[]? bag = null)
    {
        if (party.Count is < 1 or > 6)
        {
            throw new ArgumentException("A party has 1–6 creatures.", nameof(party));
        }

        if (bag?.Length > byte.MaxValue)
        {
            throw new ArgumentException($"A bag holds at most {byte.MaxValue} different items.", nameof(bag));
        }

        Party = party;
        Bag = bag ?? [];
        Order = new byte[party.Count];
        for (int i = 0; i < party.Count; i++)
        {
            Order[i] = (byte)(i + 1);
        }
    }

    /// <summary>The party in the order it was given. Never reordered.</summary>
    public IReadOnlyList<Creature> Party { get; }

    /// <summary>The player's items. A used-up item keeps its slot, with none left.</summary>
    public ItemSlot[] Bag { get; }

    /// <summary>
    /// Current party order as 1-based indexes into <see cref="Party"/>. <c>Order[0]</c> is the
    /// active creature (still "active" after fainting, until replaced).
    /// </summary>
    public byte[] Order { get; }

    private MoveDetails _lastMove;

    public ActiveCreature Active { get; } = new();

    /// <summary>Move id the player last selected (0 = none; <see cref="SkipTurnMove"/> = skipped).</summary>
    public byte LastSelectedMove { get; set; }

    /// <summary>Move id the player last used (0 = none).</summary>
    public byte LastUsedMove { get; set; }

    /// <summary>Last move slot picked in the menu and whether the last move used can be Countered.</summary>
    public ref MoveDetails LastMove => ref _lastMove;

    /// <summary>The creature at 1-based party <paramref name="position"/> in the current order.</summary>
    public Creature Get(int position) => Party[Order[position - 1] - 1];

    /// <summary>The stored data of the active creature.</summary>
    public Creature Stored => Get(1);

    /// <summary>Current party position (1-based) of the first creature with HP left, or 0 if none.</summary>
    public byte FindFirstAlive()
    {
        for (int i = 0; i < Order.Length; i++)
        {
            if (!Party[Order[i] - 1].IsFainted)
            {
                return (byte)(i + 1);
            }
        }

        return 0;
    }
}
