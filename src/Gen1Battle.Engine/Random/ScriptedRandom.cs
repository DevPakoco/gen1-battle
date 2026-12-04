namespace Gen1Battle.Random;

/// <summary>
/// Returns a fixed list of rolls, for tests. Throws if the engine asks for more rolls than were
/// given; <see cref="AssertExhausted"/> throws if some were left unused.
/// </summary>
public sealed class ScriptedRandom : IBattleRandom
{
    private readonly byte[] _rolls;

    public ScriptedRandom(params byte[] rolls)
    {
        _rolls = rolls;
    }

    /// <summary>Number of rolls used so far.</summary>
    public int Used { get; private set; }

    public int Remaining => _rolls.Length - Used;

    public bool IsExhausted => Remaining == 0;

    public byte Next()
    {
        if (Used >= _rolls.Length)
        {
            throw new ScriptedRandomException($"The engine asked for roll #{Used + 1} but only {_rolls.Length} were scripted.");
        }

        return _rolls[Used++];
    }

    public void AssertExhausted()
    {
        if (!IsExhausted)
        {
            throw new ScriptedRandomException($"{Remaining} of {_rolls.Length} scripted rolls were not used (next unused: roll #{Used + 1} = {_rolls[Used]}).");
        }
    }
}

public sealed class ScriptedRandomException : Exception
{
    public ScriptedRandomException(string message)
        : base(message)
    {
    }

    public ScriptedRandomException()
    {
    }

    public ScriptedRandomException(string message, Exception inner)
        : base(message, inner)
    {
    }
}
