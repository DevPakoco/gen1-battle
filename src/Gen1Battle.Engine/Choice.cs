namespace Gen1Battle;

/// <summary>One of the two sides of a battle. P1 is the external-clock Game Boy (see docs/mechanics.md).</summary>
public enum Player : byte
{
    P1 = 0,
    P2 = 1,
}

public static class PlayerExtensions
{
    public static Player Foe(this Player player) => player == Player.P1 ? Player.P2 : Player.P1;
}

public enum ChoiceType : byte
{
    Pass,
    Move,
    Switch,
    Item,
    /// <summary>Not in the original games. See <see cref="Choice.Idle"/>.</summary>
    Idle,
}

/// <summary>
/// A player's decision for one update.
/// Move: <see cref="Data"/> is the move slot 1–4, or 0 for Struggle / a forced move.
/// Switch: <see cref="Data"/> is the party position 2–6 (position 1 is the active creature).
/// Item: <see cref="Data"/> is the bag slot, starting at 1.
/// </summary>
public readonly record struct Choice(ChoiceType Type, byte Data)
{
    /// <summary>The party position 1–6 an item is used on. Only for items.</summary>
    public byte Target { get; init; }

    /// <summary>The move slot 1–4 an item restores PP to, or 0. Only for items.</summary>
    public byte MoveSlot { get; init; }

    public static Choice Pass => default;

    /// <summary>
    /// The creature sits out the turn. The original games don't have this choice: it's for games built on the
    /// engine where only one player may act. <see cref="Battle.CanIdle"/> says when it's allowed.
    /// </summary>
    public static Choice Idle => new(ChoiceType.Idle, 0);

    public static Choice Move(byte slot) => new(ChoiceType.Move, slot);

    public static Choice Switch(byte position) => new(ChoiceType.Switch, position);

    public static Choice Item(byte slot, byte target = 1, byte moveSlot = 0) =>
        new(ChoiceType.Item, slot) { Target = target, MoveSlot = moveSlot };

    public override string ToString() => Type switch
    {
        ChoiceType.Pass => "pass",
        ChoiceType.Idle => "idle",
        ChoiceType.Move => $"move {Data}",
        ChoiceType.Item => MoveSlot == 0 ? $"item {Data} on {Target}" : $"item {Data} on {Target}, move {MoveSlot}",
        _ => $"switch {Data}",
    };
}

/// <summary>Outcome of an update, from Player 1's point of view.</summary>
public enum ResultType : byte
{
    /// <summary>The battle continues.</summary>
    None,
    Win,
    Lose,
    Tie,
}

/// <summary>
/// Result of <see cref="Battle.Update"/>. When <see cref="Type"/> is <see cref="ResultType.None"/>,
/// <see cref="P1"/> and <see cref="P2"/> say what kind of choice each player must make next.
/// </summary>
public readonly record struct BattleResult(ResultType Type, ChoiceType P1, ChoiceType P2)
{
    /// <summary>The battle continues and both players choose a move or a switch.</summary>
    public static BattleResult Default => new(ResultType.None, ChoiceType.Move, ChoiceType.Move);

    public static BattleResult Win => new(ResultType.Win, ChoiceType.Pass, ChoiceType.Pass);

    public static BattleResult Lose => new(ResultType.Lose, ChoiceType.Pass, ChoiceType.Pass);

    public static BattleResult Tie => new(ResultType.Tie, ChoiceType.Pass, ChoiceType.Pass);

    public bool IsOver => Type != ResultType.None;
}
