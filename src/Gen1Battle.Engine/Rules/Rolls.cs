// Roll formulas checked against pokeyellow engine/battle/core.asm; the shape follows pkmn/engine
// src/lib/gen1/mechanics.zig `Rolls` (MIT, Copyright (c) 2021-2026 pkmn contributors; see
// THIRD_PARTY_NOTICES.md), cartridge mode only.
namespace Gen1Battle.Rules;

/// <summary>
/// Every random roll the engine makes, one method per row of docs/mechanics.md.
/// Keeping them here makes the roll order easy to audit.
/// </summary>
internal static class Rolls
{
    /// <summary>Lowest accepted value of the damage roll (R9).</summary>
    public const byte MinDamageRoll = 217;

    /// <summary>Cartridge <c>n percent</c>: <c>n × 255 / 100</c>.</summary>
    public static byte Percent(int n) => (byte)(n * 255 / 100);

    /// <summary>R1: on a speed tie, P1 (external clock) moves first if <c>X &lt; 50 percent + 1</c>.</summary>
    public static bool SpeedTie(Battle battle) => battle.Random.Next() < Percent(50) + 1;

    /// <summary>R8 (<c>CriticalHitTest</c>): crit if <c>X</c> rotated left 3 bits is below <paramref name="rate"/>.</summary>
    public static bool CriticalHit(Battle battle, byte rate) => RotateLeft(battle.Random.Next(), 3) < rate;

    /// <summary>R9 (<c>RandomizeDamage</c>): rotate <c>X</c> right 1 bit and re-roll until it is at least 217.</summary>
    public static byte Damage(Battle battle)
    {
        while (true)
        {
            byte r = RotateLeft(battle.Random.Next(), 7);
            if (r >= MinDamageRoll)
            {
                return r;
            }
        }
    }

    /// <summary>R10 (<c>MoveHitTest</c>): hit if <c>X &lt; accuracy</c>, so even 255 misses 1 time in 256.</summary>
    public static bool Hit(Battle battle, byte accuracy) => battle.Random.Next() < accuracy;

    /// <summary>
    /// R11 (<c>ApplyAttackToEnemyPokemon</c>): Psywave power, re-rolled until below <paramref name="max"/>.
    /// The cartridge's two Game Boys disagree on whether 0 is re-rolled; like pkmn we allow 0
    /// (see docs/mechanics.md).
    /// </summary>
    public static byte Psywave(Battle battle, byte max)
    {
        while (true)
        {
            byte x = battle.Random.Next();
            if (x < max)
            {
                return x;
            }
        }
    }

    /// <summary>R3 (<c>CheckPlayerStatusConditions</c>): a confused creature hurts itself if <c>X &gt;= 50 percent + 1</c>.</summary>
    public static bool Confused(Battle battle) => battle.Random.Next() >= Percent(50) + 1;

    /// <summary>R4 (<c>CheckPlayerStatusConditions</c>): fully paralysed if <c>X &lt; 25 percent</c>.</summary>
    public static bool Paralyzed(Battle battle) => battle.Random.Next() < Percent(25);

    /// <summary>
    /// R13 / R15 (<c>FreezeBurnParalyzeEffect</c>, <c>FlinchSideEffect</c>): <c>X &lt; 10 percent + 1</c>
    /// for the low chance, <c>X &lt; 30 percent + 1</c> for the high one.
    /// </summary>
    public static bool SecondaryChance(Battle battle, bool low) =>
        battle.Random.Next() < 1 + (low ? Percent(10) : Percent(30));

    /// <summary>R14 (<c>PoisonEffect</c>): <c>X &lt; 20 percent + 1</c>, or <c>X &lt; 40 percent + 1</c> for the high chance.</summary>
    public static bool PoisonChance(Battle battle, bool low) =>
        battle.Random.Next() < 1 + (low ? Percent(20) : Percent(40));

    /// <summary>R16 (<c>StatModifierDownEffect</c>): a secondary stat drop happens if <c>X &lt; 33 percent + 1</c>.</summary>
    public static bool Unboost(Battle battle) => battle.Random.Next() < Percent(33) + 1;

    /// <summary>R17 (<c>ConfusionSideEffect</c>): <c>X &lt; 10 percent</c> (no +1).</summary>
    public static bool ConfusionChance(Battle battle) => battle.Random.Next() < Percent(10);

    /// <summary>R18 (<c>ConfusionSideEffectSuccess</c>): confused for <c>(X &amp; 3) + 2</c> turns.</summary>
    public static byte ConfusionDuration(Battle battle) => (byte)((battle.Random.Next() & 3) + 2);

    /// <summary>R19 (<c>SleepEffect</c>): re-roll until <c>X &amp; 7</c> is not 0; that is the sleep counter (1–7).</summary>
    public static byte SleepDuration(Battle battle)
    {
        while (true)
        {
            int r = battle.Random.Next() & 7;
            if (r != 0)
            {
                return (byte)r;
            }
        }
    }

    /// <summary>R6 / R20 (<c>ThrashPetalDanceEffect</c>, <c>BideEffect</c>): <c>(X &amp; 1) + 2</c> turns.</summary>
    public static byte AttackingDuration(Battle battle) => (byte)((battle.Random.Next() & 1) + 2);

    /// <summary>
    /// R7 / R12 (<c>TrappingEffect</c>, <c>TwoToFiveAttacksEffect</c>): <c>X &amp; 3</c>; if that is 2 or
    /// more, re-roll once and take the new <c>X &amp; 3</c>. Returns that value + 2 (2–5).
    /// </summary>
    public static byte Distribution(Battle battle)
    {
        int r = battle.Random.Next() & 3;
        if (r >= 2)
        {
            r = battle.Random.Next() & 3;
        }

        return (byte)(r + 2);
    }

    /// <summary>R22 (<c>DisableEffect</c>): <c>(X &amp; 7) + 1</c> turns.</summary>
    public static byte DisableDuration(Battle battle) => (byte)((battle.Random.Next() & 7) + 1);

    /// <summary>
    /// R21 / R23 (<c>DisableEffect</c>, <c>MimicEffect</c>): re-roll until <c>X &amp; 3</c> is a filled
    /// slot (and, when <paramref name="checkPP"/>, one with PP left). Returns the 1-based slot.
    /// </summary>
    public static byte MoveSlot(Battle battle, ReadOnlySpan<State.MoveSlot> moves, bool checkPP)
    {
        while (true)
        {
            int r = battle.Random.Next() & 3;
            if (!moves[r].IsEmpty && (!checkPP || moves[r].PP > 0))
            {
                return (byte)(r + 1);
            }
        }
    }

    /// <summary>
    /// R24 (<c>MetronomePickMove</c>): re-roll until <c>X</c> is a move id other than 0, Metronome and
    /// Struggle. The cartridge rejects ids from Struggle's (the last move) up; we reject Struggle's id
    /// and every id past the last move, which is the same with the cartridge's move list.
    /// </summary>
    public static byte Metronome(Battle battle)
    {
        Data.GameData data = battle.Data;
        byte struggle = data.MoveId(Data.MoveTag.Struggle);
        while (true)
        {
            byte r = battle.Random.Next();
            if (r == 0 || r > data.Moves.Count || r == struggle || data.GetMove(r).Effect == Data.MoveEffect.Metronome)
            {
                continue;
            }

            return r;
        }
    }

    /// <summary>8-bit rotate left (<c>rlc</c>); rotating left 7 is rotating right 1 (<c>rrc</c>).</summary>
    internal static byte RotateLeft(byte value, int bits) => (byte)((value << bits) | (value >> (8 - bits)));
}
