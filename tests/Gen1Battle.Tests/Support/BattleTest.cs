// Test harness ported from pkmn/engine src/lib/gen1/test.zig `Test` (MIT, Copyright (c)
// 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Data;
using Gen1Battle.Logging;
using Gen1Battle.Random;
using Gen1Battle.State;
using Xunit.Sdk;

namespace Gen1Battle.Tests;

/// <summary>
/// Runs a battle with a fixed list of rolls and checks it against expectations.
/// <list type="bullet">
/// <item>Add expected events to <see cref="ExpectedLog"/> (helpers like <see cref="Switched"/> build them).</item>
/// <item>Change expected HP on <see cref="Expected"/> (a copy of the parties that the engine never touches).</item>
/// <item><see cref="Update"/> runs the battle and checks the new events and every creature's HP.</item>
/// <item><see cref="Verify"/> also checks that every scripted roll was used.</item>
/// </list>
/// The first <see cref="Update"/> with real choices starts the battle first, expecting both sides to send out
/// their first creature. To test the start itself, call <see cref="Update"/> with two passes.
/// </summary>
public sealed class BattleTest
{
    private static readonly Lazy<GameData> FixtureData = new(() =>
        GameDataLoader.LoadFile(Path.Combine(AppContext.BaseDirectory, "Fixtures", "fixture-data.json")));

    private readonly ListBattleLog _log = new();
    private readonly SwitchEvent[] _startEvents;
    private int _offset;

    public BattleTest(byte[] rolls, CreatureSetup[] p1, CreatureSetup[] p2, ItemSetup[]? p1Bag = null, ItemSetup[]? p2Bag = null)
    {
        Random = new ScriptedRandom(rolls);
        Battle = Battle.Create(Data, p1, p2, Random, p1Bag, p2Bag);
        Expected = Battle.Create(Data, p1, p2, new ScriptedRandom());

        // Taken now, before a test lowers expected HP for later turns.
        _startEvents = [Switched(P1(1)), Switched(P2(1))];
    }

    public BattleTest(CreatureSetup[] p1, CreatureSetup[] p2)
        : this([], p1, p2)
    {
    }

    /// <summary>The made-up creatures in Fixtures/fixture-data.json.</summary>
    public static GameData Data => FixtureData.Value;

    public Battle Battle { get; }

    public ScriptedRandom Random { get; }

    /// <summary>A second battle built from the same parties. Only its creatures' HP are compared.</summary>
    public Battle Expected { get; }

    public List<BattleEvent> ExpectedLog { get; } = [];

    /// <summary>Events the engine has written so far.</summary>
    public IReadOnlyList<BattleEvent> ActualLog => _log.Events;

    public static Ident P1(byte index) => new(Player.P1, index);

    public static Ident P2(byte index) => new(Player.P2, index);

    public static byte Move(string name) => Data.GetMove(name).Id;

    public static byte Item(string name) => Data.GetItem(name).Id;

    /// <summary>The expected copy of the creature at party <paramref name="index"/> (as given, 1-based).</summary>
    public Creature ExpectedCreature(Ident who) => Expected.GetSide(who.Player).Party[who.Index - 1];

    /// <summary>The engine's creature at party <paramref name="index"/> (as given, 1-based).</summary>
    public Creature ActualCreature(Ident who) => Battle.GetSide(who.Player).Party[who.Index - 1];

    /// <summary>
    /// The engine's creature at battle position <paramref name="who"/>.Index (1 is the active one), like
    /// pkmn's <c>side.get</c>. Differs from <see cref="ActualCreature"/> once the side has switched.
    /// </summary>
    public Creature ActualAt(Ident who) => Battle.GetSide(who.Player).Get(who.Index);

    /// <summary>The switch-in event for <paramref name="who"/>, from its expected state.</summary>
    public SwitchEvent Switched(Ident who)
    {
        Creature c = ExpectedCreature(who);
        return new SwitchEvent(who, c.Species.Id, c.Level, c.Hp, c.Stats.Hp, c.Status);
    }

    /// <summary>A damage event for <paramref name="who"/>, from its expected state (change its HP first).</summary>
    public DamageEvent Damaged(Ident who, DamageReason reason = DamageReason.None, Ident of = default)
    {
        Creature c = ExpectedCreature(who);
        return new DamageEvent(who, c.Hp, c.Stats.Hp, c.Status, reason, of);
    }

    /// <summary>A heal event for <paramref name="who"/>, from its expected state (change its HP first).</summary>
    public HealEvent Healed(Ident who, HealReason reason = HealReason.None, Ident of = default)
    {
        Creature c = ExpectedCreature(who);
        return new HealEvent(who, c.Hp, c.Stats.Hp, c.Status, reason, of);
    }

    /// <summary>The legal choices for <paramref name="player"/> right now.</summary>
    public Choice[] Choices(Player player, ChoiceType request = ChoiceType.Move)
    {
        var buffer = new Choice[Battle.MaxChoices];
        int n = Battle.GetChoices(player, request, buffer);
        return buffer[..n];
    }

    /// <summary>The items <paramref name="player"/> can use right now.</summary>
    public IReadOnlyList<Choice> Items(Player player, ChoiceType request = ChoiceType.Move) => Battle.GetItemChoices(player, request);

    /// <summary>The engine's active creature of <paramref name="player"/>.</summary>
    public ActiveCreature Active(Player player) => Battle.GetSide(player).Active;

    /// <summary>
    /// Starts the battle, expecting both first creatures to be sent out as they were when the test
    /// was built. HP is checked too unless <paramref name="checkHp"/> is false.
    /// </summary>
    public void Start(bool checkHp = true)
    {
        ExpectedLog.Insert(_offset, _startEvents[0]);
        ExpectedLog.Insert(_offset + 1, _startEvents[1]);
        ExpectedLog.Insert(_offset + 2, new TurnEvent(1));
        Assert.Equal(BattleResult.Default, Battle.Update(Choice.Pass, Choice.Pass, _log));
        Validate(count: 3, checkHp);
    }

    public BattleResult Update(Choice p1, Choice p2)
    {
        if (Battle.Turn == 0 && (p1, p2) != (Choice.Pass, Choice.Pass))
        {
            // Expected HP may already be lowered for the turn that follows.
            Start(checkHp: false);
        }

        BattleResult result = Battle.Update(p1, p2, _log);
        Validate();
        return result;
    }

    public void Verify()
    {
        Validate();
        Random.AssertExhausted();
    }

    /// <summary>Checks the events since the last check (or only the next <paramref name="count"/>) and all HP.</summary>
    private void Validate(int? count = null, bool checkHp = true)
    {
        List<BattleEvent> expected = ExpectedLog.Skip(_offset).Take(count ?? int.MaxValue).ToList();
        List<BattleEvent> actual = _log.Events.Skip(_offset).ToList();
        if (!expected.SequenceEqual(actual))
        {
            throw new XunitException(
                $"Log mismatch.{Environment.NewLine}Expected:{Environment.NewLine}  {string.Join(Environment.NewLine + "  ", expected)}"
                + $"{Environment.NewLine}Actual:{Environment.NewLine}  {string.Join(Environment.NewLine + "  ", actual)}");
        }

        _offset += expected.Count;
        if (!checkHp)
        {
            return;
        }

        foreach (Player player in new[] { Player.P1, Player.P2 })
        {
            IReadOnlyList<Creature> e = Expected.GetSide(player).Party;
            IReadOnlyList<Creature> a = Battle.GetSide(player).Party;
            for (int i = 0; i < e.Count; i++)
            {
                Assert.True(e[i].Hp == a[i].Hp, $"HP of {new Ident(player, (byte)(i + 1))}: expected {e[i].Hp}, actual {a[i].Hp}.");
            }
        }
    }
}
