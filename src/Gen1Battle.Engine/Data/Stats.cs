namespace Gen1Battle.Data;

/// <summary>The five Generation I stats. Used for base stats, stat experience and computed stats.</summary>
public record struct Stats(ushort Hp, ushort Attack, ushort Defense, ushort Speed, ushort Special)
{
    /// <summary>Maximum stat experience in every stat.</summary>
    public static Stats MaxStatExp => new(65535, 65535, 65535, 65535, 65535);
}

/// <summary>Determinant values (0–15). The HP DV is derived from the other four.</summary>
public readonly record struct DVs(byte Attack, byte Defense, byte Speed, byte Special)
{
    public static DVs Max => new(15, 15, 15, 15);

    /// <summary>The HP DV: the low bit of each other DV, Attack first.</summary>
    public byte Hp => (byte)(((Attack & 1) << 3) | ((Defense & 1) << 2) | ((Speed & 1) << 1) | (Special & 1));

    public void Validate()
    {
        if (Attack > 15 || Defense > 15 || Speed > 15 || Special > 15)
        {
            throw new ArgumentOutOfRangeException(nameof(DVs), this, "Every DV must be 0–15.");
        }
    }
}
