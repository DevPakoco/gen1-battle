using Gen1Battle.Data;
using Gen1Battle.Logging;
using Gen1Battle.Random;
using Gen1Battle.Rules;
using Gen1Battle.State;

namespace Gen1Battle;

/// <summary>
/// A Generation I link battle. Create it with <see cref="Create"/>, then call <see cref="Update"/>
/// with <see cref="Choice.Pass"/> for both players to send out the first creatures. After that,
/// call <see cref="Update"/> once per decision point with one choice per player; the result says
/// what each player must choose next. <see cref="GetChoices"/> lists the legal choices.
/// </summary>
/// <remarks>The API follows pkmn/engine's (MIT); see THIRD_PARTY_NOTICES.md.</remarks>
public sealed partial class Battle
{
    /// <summary>
    /// Most choices <see cref="GetChoices"/> can give: moves 1–4 (or Struggle) plus switches to positions 2–6.
    /// </summary>
    public const int MaxChoices = 9;

    private readonly Side[] _sides;
    private IBattleLog _log = NullBattleLog.Instance;
    private BattleResult? _lastResult;

    public Battle(GameData data, Side p1, Side p2, IBattleRandom random)
    {
        Data = data;
        _sides = [p1, p2];
        Random = random;
    }

    public GameData Data { get; }

    public IBattleRandom Random { get; }

    /// <summary>Turn number. 0 until the first <see cref="Update"/>.</summary>
    public ushort Turn { get; private set; }

    /// <summary>Last damage dealt by either side (used by Counter, Bide and trapping moves).</summary>
    public ushort LastDamage { get; internal set; }

    /// <summary>Result of the last <see cref="Update"/>, or null before the first.</summary>
    public BattleResult? LastResult => _lastResult;

    /// <summary>
    /// Creates a battle. Players can only use items if they are given a bag, as link battles don't allow them.
    /// </summary>
    public static Battle Create(
        GameData data,
        IReadOnlyList<CreatureSetup> p1,
        IReadOnlyList<CreatureSetup> p2,
        IBattleRandom random,
        IReadOnlyList<ItemSetup>? p1Bag = null,
        IReadOnlyList<ItemSetup>? p2Bag = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(p1);
        ArgumentNullException.ThrowIfNull(p2);
        return new Battle(data, CreateSide(data, p1, p1Bag), CreateSide(data, p2, p2Bag), random);
    }

    public Side GetSide(Player player) => _sides[(int)player];

    public Side GetFoe(Player player) => _sides[(int)player.Foe()];

    /// <summary>Ident of the player's active creature.</summary>
    public Ident ActiveIdent(Player player) => new(player, GetSide(player).Order[0]);

    /// <summary>
    /// Applies one choice per player and returns what happens next. The first call must pass
    /// <see cref="Choice.Pass"/> for both and starts the battle.
    /// </summary>
    /// <exception cref="InvalidOperationException">The battle is over.</exception>
    /// <exception cref="ArgumentException">
    /// A choice is not one of <see cref="GetChoices"/> or <see cref="GetItemChoices"/>, or <see cref="CanIdle"/> is false.
    /// </exception>
    public BattleResult Update(Choice p1, Choice p2, IBattleLog? log = null)
    {
        if (_lastResult is { IsOver: true })
        {
            throw new InvalidOperationException("The battle is over.");
        }

        ValidateChoice(Player.P1, p1);
        ValidateChoice(Player.P2, p2);

        _log = log ?? NullBattleLog.Instance;
        try
        {
            BattleResult result = Turn == 0 ? Start() : DoUpdate(p1, p2);
            _lastResult = result;
            return result;
        }
        finally
        {
            _log = NullBattleLog.Instance;
        }
    }

    /// <summary>
    /// Writes the legal moves and switches for <paramref name="player"/> into <paramref name="output"/> (at
    /// least <see cref="MaxChoices"/> long) and returns how many there are. <paramref name="request"/>
    /// is the kind of choice the last <see cref="BattleResult"/> asked for. For items, see <see cref="GetItemChoices"/>.
    /// </summary>
    public int GetChoices(Player player, ChoiceType request, Span<Choice> output)
    {
        if (output.Length < MaxChoices)
        {
            throw new ArgumentException($"Output must hold at least {MaxChoices} choices.", nameof(output));
        }

        return request switch
        {
            ChoiceType.Pass => Single(output, Choice.Pass),
            ChoiceType.Switch => SwitchChoices(player, output),
            _ => MoveChoices(player, output),
        };

        static int Single(Span<Choice> output, Choice choice)
        {
            output[0] = choice;
            return 1;
        }
    }

    /// <summary>
    /// Whether <paramref name="player"/> can use <see cref="Choice.Idle"/> now, which is whenever it could open a
    /// bag. <see cref="GetChoices"/> never lists it. <paramref name="request"/> is the kind of choice the last
    /// <see cref="BattleResult"/> asked for.
    /// </summary>
    public bool CanIdle(Player player, ChoiceType request) =>
        request == ChoiceType.Move && !IsForced(GetSide(player).Active);

    private static Side CreateSide(GameData data, IReadOnlyList<CreatureSetup> setups, IReadOnlyList<ItemSetup>? bag)
    {
        if (setups.Count is < 1 or > 6)
        {
            throw new ArgumentException("A party has 1–6 creatures.", nameof(setups));
        }

        return new Side(
            setups.Select(s => CreateCreature(data, s)).ToArray(),
            bag?.Select(i => new ItemSlot(data.GetItem(i.Item).Id, i.Count)).ToArray());
    }

    private static Creature CreateCreature(GameData data, CreatureSetup setup)
    {
        SpeciesData species = data.GetSpecies(setup.Species);
        if (setup.Moves.Length is < 1 or > 4)
        {
            throw new ArgumentException($"{setup.Species}: a creature has 1–4 moves.", nameof(setup));
        }

        if (setup.Level is < 1 or > 100)
        {
            throw new ArgumentException($"{setup.Species}: level must be 1–100.", nameof(setup));
        }

        if (setup.PP is not null && setup.PP.Count != setup.Moves.Length)
        {
            throw new ArgumentException($"{setup.Species}: give one PP value per move.", nameof(setup));
        }

        if (setup.PPUps is not null && (setup.PPUps.Count != setup.Moves.Length || setup.PPUps.Any(n => n > 3)))
        {
            throw new ArgumentException($"{setup.Species}: give 0–3 PP Ups per move.", nameof(setup));
        }

        setup.Dvs.Validate();
        Stats stats = StatCalc.Calc(species.BaseStats, setup.Dvs, setup.StatExp, setup.Level);

        var moves = new MoveSlot[4];
        byte[] ppUps = [3, 3, 3, 3];
        for (int i = 0; i < setup.Moves.Length; i++)
        {
            MoveData move = data.GetMove(setup.Moves[i]);
            ppUps[i] = setup.PPUps?[i] ?? 3;
            byte pp = setup.PP?[i] ?? move.GetMaxPP(ppUps[i]);
            if (pp > 63)
            {
                throw new ArgumentException($"{setup.Species}: PP is stored in 6 bits (max 63).", nameof(setup));
            }

            moves[i] = new MoveSlot(move.Id, pp);
        }

        ushort hp = setup.Hp ?? stats.Hp;
        if (hp > stats.Hp)
        {
            throw new ArgumentException($"{setup.Species}: HP {hp} is above max HP {stats.Hp}.", nameof(setup));
        }

        return new Creature(species, setup.Level, stats, moves, hp, setup.Status) { PPUps = ppUps };
    }

    private void ValidateChoice(Player player, Choice choice)
    {
        ChoiceType request;
        if (_lastResult is null)
        {
            request = ChoiceType.Pass;
        }
        else
        {
            BattleResult last = _lastResult.Value;
            request = player == Player.P1 ? last.P1 : last.P2;
        }

        if (choice.Type == ChoiceType.Idle)
        {
            if (!CanIdle(player, request))
            {
                throw new ArgumentException($"{player}: can't idle now. See {nameof(CanIdle)}.");
            }

            return;
        }

        if (choice.Type == ChoiceType.Item)
        {
            if (!GetItemChoices(player, request).Contains(choice))
            {
                throw new ArgumentException($"{player}: '{choice}' is not a legal choice. See {nameof(GetItemChoices)}.");
            }

            return;
        }

        Span<Choice> legal = stackalloc Choice[MaxChoices];
        int n = GetChoices(player, request, legal);
        if (!legal[..n].Contains(choice))
        {
            throw new ArgumentException($"{player}: '{choice}' is not a legal choice (legal: {string.Join(", ", legal[..n].ToArray())}).");
        }
    }

    private int SwitchChoices(Player player, Span<Choice> output)
    {
        Side side = GetSide(player);
        int n = 0;
        for (int position = 2; position <= side.Order.Length; position++)
        {
            if (!side.Get(position).IsFainted)
            {
                output[n++] = Choice.Switch((byte)position);
            }
        }

        if (n == 0)
        {
            output[n++] = Choice.Pass;
        }

        return n;
    }

    private int MoveChoices(Player player, Span<Choice> output)
    {
        Side side = GetSide(player);
        Side foe = GetFoe(player);
        ActiveCreature active = side.Active;
        ref Volatiles volatiles = ref active.Volatiles;
        byte status = side.Stored.Status;

        // No input on the cartridge: the move is chosen automatically.
        if (IsForced(active))
        {
            output[0] = Choice.Move(0);
            return 1;
        }

        int n = 0;
        for (int position = 2; position <= side.Order.Length; position++)
        {
            if (!side.Get(position).IsFainted)
            {
                output[n++] = Choice.Switch((byte)position);
            }
        }

        // These all happen after "FIGHT" but before a move can be picked.
        if (volatiles.Bide || volatiles.Binding || foe.Active.Volatiles.Binding
            || Status.IsFrozen(status) || Status.IsAsleep(status))
        {
            output[n++] = Choice.Move(0);
            return n;
        }

        int before = n;
        for (int slot = 1; slot <= 4; slot++)
        {
            MoveSlot m = active.Moves[slot - 1];
            if (m.IsEmpty)
            {
                break;
            }

            if (m.PP == 0 || volatiles.DisabledSlot == slot)
            {
                continue;
            }

            output[n++] = Choice.Move((byte)slot);
        }

        if (n == before)
        {
            output[n++] = Choice.Move(0);
        }

        return n;
    }

    internal static bool IsForced(ActiveCreature active)
    {
        Volatiles v = active.Volatiles;
        return v.Recharging || v.Rage || v.Thrashing || v.Charging;
    }
}
