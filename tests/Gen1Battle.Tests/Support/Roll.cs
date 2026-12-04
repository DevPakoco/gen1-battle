// Roll names from pkmn/engine src/lib/gen1/test.zig (MIT, Copyright (c) 2021-2026 pkmn
// contributors; see THIRD_PARTY_NOTICES.md), cartridge values.
namespace Gen1Battle.Tests;

/// <summary>Named roll values for scripted battles (see "Every roll" in docs/mechanics.md).</summary>
public static class Roll
{
    /// <summary>R10: hits any move (0 &lt; accuracy).</summary>
    public const byte Hit = 0;

    /// <summary>R10: misses any move, even one with accuracy 255 (the 1/256 miss).</summary>
    public const byte Miss = 255;

    /// <summary>R8: crit for any non-zero rate (0 rotated is 0).</summary>
    public const byte Crit = 0;

    /// <summary>R8: no crit (255 rotated is 255, never below the rate).</summary>
    public const byte NoCrit = 255;

    /// <summary>R9: 179 rotated right is 217, the lowest damage roll.</summary>
    public const byte MinDamage = 179;

    /// <summary>R9: 255 rotated right is 255, the highest damage roll.</summary>
    public const byte MaxDamage = 255;

    /// <summary>R1: P1 wins the speed tie.</summary>
    public const byte TieP1 = 0;

    /// <summary>R1: P2 wins the speed tie.</summary>
    public const byte TieP2 = 255;

    /// <summary>Fails every secondary chance (R13–R17).</summary>
    public const byte NoProc = 255;

    /// <summary>R13 / R15: passes the low (10%) chance, <c>X &lt; 26</c>.</summary>
    public const byte LowProc = 25;

    /// <summary>R13 / R15: passes only the high (30%) chance, <c>26 &lt;= X &lt; 77</c>.</summary>
    public const byte HighProc = 76;

    /// <summary>R14: passes the low (20%) poison chance, <c>X &lt; 52</c>.</summary>
    public const byte PoisonLowProc = 51;

    /// <summary>R14: passes only the high (40%) poison chance, <c>52 &lt;= X &lt; 103</c>.</summary>
    public const byte PoisonHighProc = 102;

    /// <summary>R16: secondary stat drop happens, <c>X &lt; 85</c>.</summary>
    public const byte UnboostProc = 84;

    /// <summary>R16: secondary stat drop does not happen.</summary>
    public const byte UnboostNoProc = 85;

    /// <summary>R17: secondary confusion happens, <c>X &lt; 25</c>.</summary>
    public const byte ConfusionProc = 24;

    /// <summary>R17: secondary confusion does not happen.</summary>
    public const byte ConfusionNoProc = 25;

    /// <summary>R4: fully paralysed, <c>X &lt; 63</c>.</summary>
    public const byte FullyParalyzed = 62;

    /// <summary>R4: can move despite paralysis.</summary>
    public const byte NotFullyParalyzed = 63;

    /// <summary>R3: hurts itself in confusion, <c>X &gt;= 128</c>.</summary>
    public const byte ConfusedSelfHit = 255;

    /// <summary>R3: moves despite confusion.</summary>
    public const byte ConfusedCanMove = 0;

    /// <summary>R18: <c>(X &amp; 3) + 2</c> turns of confusion.</summary>
    public static byte ConfusionTurns(int turns) => (byte)(turns - 2);

    /// <summary>R19: a sleep counter of <paramref name="turns"/> (1–7) on the first try.</summary>
    public static byte SleepTurns(int turns) => (byte)turns;
}
