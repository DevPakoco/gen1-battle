using Gen1Battle.Data;

namespace Gen1Battle.Rules;

/// <summary>Stat formula (pokeyellow <c>home/move_mon.asm: CalcStat</c>).</summary>
public static class StatCalc
{
    /// <summary>
    /// <c>((base + dv) × 2 + ⌈√statExp⌉ / 4) × level / 100 + 5</c>; for HP the last term is
    /// <c>level + 10</c>. The square root is capped at 255, as the cartridge's search loop stops there.
    /// </summary>
    public static ushort Calc(bool isHp, int baseStat, int dv, int statExp, int level)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(level, 100);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(dv, 15);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(statExp, 65535);

        int bonus = CeilSqrt(statExp) / 4;
        int core = (2 * (baseStat + dv)) + bonus;
        return (ushort)((core * level / 100) + (isHp ? level + 10 : 5));
    }

    public static Stats Calc(Stats baseStats, DVs dvs, Stats statExp, int level) => new(
        Calc(true, baseStats.Hp, dvs.Hp, statExp.Hp, level),
        Calc(false, baseStats.Attack, dvs.Attack, statExp.Attack, level),
        Calc(false, baseStats.Defense, dvs.Defense, statExp.Defense, level),
        Calc(false, baseStats.Speed, dvs.Speed, statExp.Speed, level),
        Calc(false, baseStats.Special, dvs.Special, statExp.Special, level));

    /// <summary>Smallest n with n² ≥ value, at most 255.</summary>
    internal static int CeilSqrt(int value)
    {
        int n = 0;
        while (n < 255 && n * n < value)
        {
            n++;
        }

        return n;
    }
}
