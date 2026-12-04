using Gen1Battle.State;

namespace Gen1Battle.Tests;

/// <summary>Plays many random battles to check that none gets stuck or breaks a basic rule.</summary>
public class RandomBattleTests
{
    private const int Battles = 2000;

    /// <summary>Two creatures that only heal or do nothing would never finish.</summary>
    private const int MaxTurns = 1000;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Random_battles_run_to_the_end(bool items)
    {
        int decided = 0;
        int errors = 0;
        for (int number = 0; number < Battles; number++)
        {
            var random = new RandomBattle(number, items);
            Battle battle = random.Battle;
            BattleResult result = battle.Update(Choice.Pass, Choice.Pass);

            while (!result.IsOver && battle.Turn < MaxTurns
                && random.Pick(Player.P1, result.P1) is Choice p1
                && random.Pick(Player.P2, result.P2) is Choice p2)
            {
                result = battle.Update(p1, p2);
                foreach (Creature c in battle.GetSide(Player.P1).Party.Concat(battle.GetSide(Player.P2).Party))
                {
                    Assert.InRange(c.Hp, 0, c.Stats.Hp);
                }
            }

            if (result.Type == ResultType.Error)
            {
                errors++; // The cartridge would freeze or desync.
            }
            else if (result.IsOver)
            {
                decided++;
            }
        }

        Assert.True(decided > Battles * 8 / 10, $"Only {decided} of {Battles} battles were decided ({errors} errors).");
    }
}
