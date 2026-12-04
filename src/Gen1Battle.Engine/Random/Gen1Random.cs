namespace Gen1Battle.Random;

/// <summary>
/// The link-battle generator (pokeyellow <c>BattleRandom</c>). Nine seed bytes are returned in
/// order; after the ninth, every byte is replaced with <c>5 × b + 1</c> and reading starts again.
/// See docs/mechanics.md.
/// </summary>
public sealed class Gen1Random : IBattleRandom
{
    /// <summary>Number of seed bytes that are read.</summary>
    public const int Length = 9;

    /// <summary>The cable-club exchange rejects bytes at or above the serial preamble byte ($FD).</summary>
    public const byte MaxSeedByte = 252;

    private readonly byte[] _list = new byte[Length];

    /// <summary>
    /// Creates the generator from the seed list exchanged over the cable. Takes 9 or 10 bytes (the
    /// cartridge exchanges 10 but never reads the 10th). Every byte must be 0–252.
    /// </summary>
    public Gen1Random(ReadOnlySpan<byte> seed)
    {
        if (seed.Length is not (Length or Length + 1))
        {
            throw new ArgumentException("The seed must be 9 or 10 bytes.", nameof(seed));
        }

        for (int i = 0; i < seed.Length; i++)
        {
            if (seed[i] > MaxSeedByte)
            {
                throw new ArgumentException($"Seed byte {i} is {seed[i]}; seed bytes must be 0–{MaxSeedByte}.", nameof(seed));
            }
        }

        seed[..Length].CopyTo(_list);
    }

    private Gen1Random(byte[] list, int index)
    {
        list.CopyTo(_list, 0);
        Index = index;
    }

    /// <summary>Position of the next byte to read (0–8).</summary>
    public int Index { get; private set; }

    /// <summary>The current list of nine bytes.</summary>
    public ReadOnlySpan<byte> State => _list;

    public byte Next()
    {
        byte value = _list[Index];
        Index++;
        if (Index < Length)
        {
            return value;
        }

        Index = 0;
        for (int i = 0; i < Length; i++)
        {
            _list[i] = (byte)((5 * _list[i]) + 1);
        }

        return value;
    }

    public Gen1Random Clone() => new(_list, Index);
}
