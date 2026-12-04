using Gen1Battle.Data;
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Sitting out a turn, which the original games don't have. Player 1 idles in each test.</summary>
public class IdleTests
{
    private static readonly CreatureSetup Foe = new("Puffnurse", "Flop");

    [Theory]
    [InlineData(0)]
    [InlineData(Status.Paralysis)]
    [InlineData(Status.Freeze)]
    [InlineData(3)] // Asleep for 3 turns, which don't pass.
    public void Nothing_happens_to_the_idle_creature(byte status)
    {
        // No rolls: an idle creature can't be fully paralyzed or hurt itself in confusion.
        var t = new BattleTest([], [new("Gnawrat", "Bump") { Status = status }], [Foe]);
        t.Start();
        t.Active(Player.P1).Volatiles.Confusion = true;
        t.Active(Player.P1).Volatiles.ConfusionTurns = 3;

        FoeFlops(t);
        t.Update(Choice.Idle, Choice.Move(1));
        t.Verify();
        Assert.Equal(status, t.ActualCreature(P1(1)).Status);
        Assert.Equal(3, t.Active(Player.P1).Volatiles.ConfusionTurns);
    }

    [Fact]
    public void Both_players_can_idle()
    {
        var t = new BattleTest([TieP1], [Foe], [Foe]);
        t.Start();
        t.ExpectedLog.Add(new TurnEvent(2));
        t.Update(Choice.Idle, Choice.Idle);
    }

    [Fact]
    public void Poison_still_hurts()
    {
        var t = new BattleTest([], [new("Gnawrat", "Bump") { Status = Status.Poison }], [Foe]);
        t.Start();

        t.ExpectedCreature(P1(1)).Hp -= (ushort)(t.ExpectedCreature(P1(1)).Stats.Hp / 16);
        t.ExpectedLog.Add(t.Damaged(P1(1), DamageReason.Poison));
        FoeFlops(t);
        t.Update(Choice.Idle, Choice.Move(1));
        t.Verify();
    }

    [Fact]
    public void Trapping_move_goes_on_while_its_user_idles()
    {
        // Two attacks in total: idling uses up the second one.
        var t = new BattleTest([0, NoCrit, MinDamage, Hit], [new("Gnawrat", "Coil")], [Foe]);
        t.Battle.Update(Choice.Pass, Choice.Pass);
        t.Battle.Update(Choice.Move(1), Choice.Move(1));
        Assert.True(t.Active(Player.P1).Volatiles.Binding);

        t.Battle.Update(Choice.Idle, Choice.Move(0));
        Assert.False(t.Active(Player.P1).Volatiles.Binding);
    }

    [Fact]
    public void Cannot_idle_while_recharging()
    {
        var t = new BattleTest([NoCrit, MinDamage, Hit], [new("Gnawrat", "Overload Beam")], [Foe]);
        t.Battle.Update(Choice.Pass, Choice.Pass);
        Assert.True(t.Battle.CanIdle(Player.P1, ChoiceType.Move));
        t.Battle.Update(Choice.Move(1), Choice.Move(1));

        Assert.False(t.Battle.CanIdle(Player.P1, ChoiceType.Move));
        Assert.Throws<ArgumentException>(() => t.Battle.Update(Choice.Idle, Choice.Move(1)));
    }

    [Fact]
    public void Is_never_listed_as_a_choice()
    {
        var t = new BattleTest([], [new("Gnawrat", "Bump")], [Foe]);
        t.Start();
        Assert.Equal(new[] { Choice.Move(1) }, t.Choices(Player.P1));
        Assert.Empty(t.Items(Player.P1));
    }

    private static void FoeFlops(BattleTest t)
    {
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        t.ExpectedLog.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        t.ExpectedLog.Add(new TurnEvent(2));
    }
}
