using Gen1Battle.Random;

namespace Gen1Battle.Tests;

public class Gen1RandomTests
{
    [Fact]
    [Source("core.asm:BattleRandom")]
    public void Returns_the_nine_seed_bytes_then_updates_each_to_5b_plus_1()
    {
        var rng = new Gen1Random([10, 20, 30, 40, 50, 60, 70, 80, 90, 252]);

        byte[] first = Enumerable.Range(0, 9).Select(_ => rng.Next()).ToArray();
        Assert.Equal(new byte[] { 10, 20, 30, 40, 50, 60, 70, 80, 90 }, first);

        // 5 × 10 + 1 = 51, 5 × 60 + 1 = 301 mod 256 = 45, 5 × 90 + 1 = 451 mod 256 = 195.
        byte[] second = Enumerable.Range(0, 9).Select(_ => rng.Next()).ToArray();
        Assert.Equal(new byte[] { 51, 101, 151, 201, 251, 45, 95, 145, 195 }, second);
        Assert.Equal(0, rng.Index);
    }

    [Fact]
    public void Ignores_the_tenth_seed_byte()
    {
        var nine = new Gen1Random([1, 2, 3, 4, 5, 6, 7, 8, 9]);
        var ten = new Gen1Random([1, 2, 3, 4, 5, 6, 7, 8, 9, 100]);
        for (int i = 0; i < 30; i++)
        {
            Assert.Equal(nine.Next(), ten.Next());
        }
    }

    [Theory]
    [InlineData(253)]
    [InlineData(255)]
    [Source("cable_club.asm: seed bytes below SERIAL_PREAMBLE_BYTE")]
    public void Rejects_seed_bytes_above_252(byte bad)
    {
        Assert.Throws<ArgumentException>(() => new Gen1Random([0, 0, 0, 0, bad, 0, 0, 0, 0]));
    }

    [Fact]
    public void Rejects_wrong_seed_length() =>
        Assert.Throws<ArgumentException>(() => new Gen1Random([1, 2, 3]));

    [Fact]
    public void Clone_continues_from_the_same_state()
    {
        var rng = new Gen1Random([7, 7, 7, 7, 7, 7, 7, 7, 7]);
        for (int i = 0; i < 5; i++)
        {
            rng.Next();
        }

        Gen1Random copy = rng.Clone();
        for (int i = 0; i < 20; i++)
        {
            Assert.Equal(rng.Next(), copy.Next());
        }
    }
}

public class ScriptedRandomTests
{
    [Fact]
    public void Returns_rolls_in_order()
    {
        var rng = new ScriptedRandom(3, 1, 4);
        Assert.Equal(3, rng.Next());
        Assert.Equal(1, rng.Next());
        Assert.Equal(4, rng.Next());
        rng.AssertExhausted();
    }

    [Fact]
    public void Throws_when_a_roll_is_missing()
    {
        var rng = new ScriptedRandom(1);
        rng.Next();
        Assert.Throws<ScriptedRandomException>(() => rng.Next());
    }

    [Fact]
    public void Throws_when_a_roll_is_left_unused()
    {
        var rng = new ScriptedRandom(1, 2);
        rng.Next();
        Assert.Throws<ScriptedRandomException>(rng.AssertExhausted);
    }
}
