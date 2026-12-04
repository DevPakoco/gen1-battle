using Gen1Battle.Random;
using Gen1Battle.State;

namespace Gen1Battle.Tests;

/// <summary>
/// A battle between random teams that make random legal choices. It depends only on its number, so the
/// same number always gives the same battle.
/// </summary>
public sealed class RandomBattle
{
    private readonly Choice[] _buffer = new Choice[Battle.MaxChoices];
    private uint _state;

    public RandomBattle(int number)
    {
        _state = (uint)number;
        P1 = Team();
        P2 = Team();
        Seed = Enumerable.Range(0, Gen1Random.Length).Select(_ => (byte)Next(Gen1Random.MaxSeedByte + 1)).ToArray();
        Battle = Battle.Create(BattleTest.Data, P1, P2, new Gen1Random(Seed));
    }

    public CreatureSetup[] P1 { get; }

    public CreatureSetup[] P2 { get; }

    public byte[] Seed { get; }

    public Battle Battle { get; }

    /// <summary>A random legal choice, or null if the player has none (a cartridge softlock).</summary>
    public Choice? Pick(Player player, ChoiceType request)
    {
        int n = Battle.GetChoices(player, request, _buffer);
        return n == 0 ? null : _buffer[Next(n)];
    }

    private CreatureSetup[] Team() => Enumerable.Range(0, 1 + Next(6)).Select(_ => Creature()).ToArray();

    private CreatureSetup Creature()
    {
        string species = Pick(BattleTest.Data.Species).Name;
        int moves = 1 + Next(4);
        return new CreatureSetup(species, Enumerable.Range(0, moves).Select(_ => Pick(BattleTest.Data.Moves).Name).Distinct().ToArray())
        {
            Level = (byte)(1 + Next(100)),
        };
    }

    private T Pick<T>(IReadOnlyList<T> items) => items[Next(items.Count)];

    // SplitMix32. System.Random does not promise the same numbers in every .NET version.
    private int Next(int max)
    {
        _state += 0x9E3779B9;
        uint z = _state;
        z = (z ^ (z >> 16)) * 0x85EBCA6B;
        z = (z ^ (z >> 13)) * 0xC2B2AE35;
        return (int)((z ^ (z >> 16)) % (uint)max);
    }
}
