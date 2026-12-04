namespace Gen1Battle.State;

/// <summary>
/// Names a creature: its player and its 1-based index in the party as it was given (not the
/// current party order). Default value means "no creature".
/// </summary>
public readonly record struct Ident(Player Player, byte Index)
{
    public bool IsNone => Index == 0;

    public override string ToString() => IsNone ? "-" : $"{(Player == Player.P1 ? "p1" : "p2")}:{Index}";
}
