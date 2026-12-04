using Gen1Battle.Data;
using Gen1Battle.Rules;

namespace Gen1Battle.Tests;

public class StatCalcTests
{
    [Theory]
    [PortedFrom("pkmn/engine gen1/data.zig: test Stats")]
    [Source("home/move_mon.asm:CalcStat")]
    [InlineData(true, 95, 0, 5120, 38, 127)]
    [InlineData(false, 91, 15, 63001, 100, 279)]
    [InlineData(false, 100, 15, 65535, 100, 298)] // √ capped at 255 → +63
    [InlineData(true, 100, 15, 65535, 100, 403)]
    [InlineData(false, 50, 8, 0, 50, 63)] // no stat exp
    [InlineData(true, 1, 0, 0, 1, 11)] // smallest possible HP
    public void Matches_the_cartridge_formula(bool isHp, int baseStat, int dv, int statExp, int level, int expected) =>
        Assert.Equal(expected, StatCalc.Calc(isHp, baseStat, dv, statExp, level));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(63001, 251)]
    [InlineData(63002, 252)]
    [InlineData(65025, 255)]
    [InlineData(65535, 255)]
    public void Square_root_rounds_up_and_caps_at_255(int value, int expected) =>
        Assert.Equal(expected, StatCalc.CeilSqrt(value));

    [Theory]
    [PortedFrom("pkmn/engine gen1/data.zig: test DVs")]
    [InlineData(15, 15, 15, 15, 15)]
    [InlineData(5, 15, 13, 13, 15)]
    [InlineData(15, 3, 10, 11, 13)]
    [InlineData(0, 0, 0, 0, 0)]
    public void Hp_DV_comes_from_the_low_bits_of_the_others(byte atk, byte def, byte spe, byte spc, byte expected) =>
        Assert.Equal(expected, new DVs(atk, def, spe, spc).Hp);
}
