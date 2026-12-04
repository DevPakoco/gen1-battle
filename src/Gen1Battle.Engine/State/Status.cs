namespace Gen1Battle.State;

/// <summary>
/// Major status, packed into one byte the way the cartridge stores it: bits 0–2 are the sleep
/// counter, then one bit each for poison, burn, freeze and paralysis. Badly poisoned is plain
/// poison plus the Toxic volatile.
/// </summary>
public static class Status
{
    public const byte None = 0;
    public const byte SleepMask = 0b0000_0111;
    public const byte Poison = 1 << 3;
    public const byte Burn = 1 << 4;
    public const byte Freeze = 1 << 5;
    public const byte Paralysis = 1 << 6;

    public static byte Sleep(int turns)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(turns, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(turns, 7);
        return (byte)turns;
    }

    public static bool IsAsleep(byte status) => (status & SleepMask) != 0;

    public static int SleepTurns(byte status) => status & SleepMask;

    public static bool IsPoisoned(byte status) => (status & Poison) != 0;

    public static bool IsBurned(byte status) => (status & Burn) != 0;

    public static bool IsFrozen(byte status) => (status & Freeze) != 0;

    public static bool IsParalyzed(byte status) => (status & Paralysis) != 0;

    public static string Name(byte status) =>
        IsAsleep(status) ? "SLP"
        : IsPoisoned(status) ? "PSN"
        : IsBurned(status) ? "BRN"
        : IsFrozen(status) ? "FRZ"
        : IsParalyzed(status) ? "PAR"
        : "OK";
}
