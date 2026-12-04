namespace Gen1Battle.Logging;

/// <summary>Receives what happens during <see cref="Battle.Update"/>, in order.</summary>
public interface IBattleLog
{
    void Write(BattleEvent e);
}

/// <summary>Discards every event.</summary>
public sealed class NullBattleLog : IBattleLog
{
    public static readonly NullBattleLog Instance = new();

    private NullBattleLog()
    {
    }

    public void Write(BattleEvent e)
    {
    }
}

/// <summary>Keeps every event in a list.</summary>
public sealed class ListBattleLog : IBattleLog
{
    public List<BattleEvent> Events { get; } = [];

    public void Write(BattleEvent e) => Events.Add(e);

    public override string ToString() => string.Join(Environment.NewLine, Events);
}
