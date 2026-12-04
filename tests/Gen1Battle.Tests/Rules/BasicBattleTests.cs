using Gen1Battle.Data;
using Gen1Battle.Logging;
using Gen1Battle.Random;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>The simplest battles: a good place to start reading.</summary>
public class BasicBattleTests
{
    [Fact]
    public void A_battle_loads_from_JSON_and_runs_a_turn()
    {
        GameData data = GameDataLoader.LoadFile(Path.Combine(AppContext.BaseDirectory, "Fixtures", "fixture-data.json"));
        var battle = Battle.Create(
            data,
            [new CreatureSetup("Sparkmouse", "Flop", "Zap"), new CreatureSetup("Boulderhog", "Bump")],
            [new CreatureSetup("Leafling", "Flop")],
            new Gen1Random([0, 1, 2, 3, 4, 5, 6, 7, 8, 9]));
        var log = new ListBattleLog();

        Assert.Equal(BattleResult.Default, battle.Update(Choice.Pass, Choice.Pass, log));
        Assert.Equal(1, battle.Turn);

        Assert.Equal(BattleResult.Default, battle.Update(Choice.Move(1), Choice.Move(1), log));
        Assert.Equal(2, battle.Turn);

        byte flop = data.GetMove("Flop").Id;
        Assert.Equal(
            new BattleEvent[]
            {
                new SwitchEvent(P1(1), 1, 100, 273, 273, Status.None),
                new SwitchEvent(P2(1), 2, 100, 293, 293, Status.None),
                new TurnEvent(1),
                new MoveEvent(P1(1), flop, P1(1)), // Sparkmouse is faster
                new ActivateEvent(P1(1), ActivateReason.Splash),
                new MoveEvent(P2(1), flop, P2(1)),
                new ActivateEvent(P2(1), ActivateReason.Splash),
                new TurnEvent(2),
            },
            log.Events);

        // No speed tie, no rolls.
        Assert.Equal(0, ((Gen1Random)battle.Random).Index);
    }

    [Fact]
    [Source("decrement_pp.asm:DecrementPP")]
    public void Using_a_move_costs_one_PP_on_both_copies()
    {
        var t = new BattleTest([new("Sparkmouse", "Flop")], [new("Leafling", "Flop")]);
        t.ExpectedLog.AddRange(
        [
            new MoveEvent(P1(1), Move("Flop"), P1(1)),
            new ActivateEvent(P1(1), ActivateReason.Splash),
            new MoveEvent(P2(1), Move("Flop"), P2(1)),
            new ActivateEvent(P2(1), ActivateReason.Splash),
            new TurnEvent(2),
        ]);

        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();

        Side side = t.Battle.GetSide(Player.P1);
        Assert.Equal(60, side.Active.Moves[0].PP);
        Assert.Equal(60, side.Stored.Moves[0].PP);
        Assert.Equal(Move("Flop"), side.LastSelectedMove);
        Assert.Equal(Move("Flop"), side.LastUsedMove);
    }

    [Theory]
    [Source("core.asm:MainInBattleLoop .speedEqual")]
    [InlineData(127, Player.P1)]
    [InlineData(128, Player.P2)]
    public void Speed_tie_P1_first_if_roll_below_128(byte roll, Player first)
    {
        var t = new BattleTest([roll], [new("Sparkmouse", "Flop")], [new("Twinmouse", "Flop")]);
        Ident a = first == Player.P1 ? P1(1) : P2(1);
        Ident b = first == Player.P1 ? P2(1) : P1(1);
        t.ExpectedLog.AddRange(
        [
            new MoveEvent(a, Move("Flop"), a),
            new ActivateEvent(a, ActivateReason.Splash),
            new MoveEvent(b, Move("Flop"), b),
            new ActivateEvent(b, ActivateReason.Splash),
            new TurnEvent(2),
        ]);

        t.Update(Choice.Move(1), Choice.Move(1));
        t.Verify();
    }

    [Fact]
    [Source("core.asm:MainInBattleLoop")]
    public void Switch_happens_before_a_move()
    {
        var t = new BattleTest(
            [new("Leafling", "Flop")],
            [new("Sparkmouse", "Flop"), new("Boulderhog", "Flop")]);
        t.ExpectedLog.AddRange(
        [
            t.Switched(P2(2)),
            new MoveEvent(P1(1), Move("Flop"), P1(1)),
            new ActivateEvent(P1(1), ActivateReason.Splash),
            new TurnEvent(2),
        ]);

        t.Update(Choice.Move(1), Choice.Switch(2));
        t.Verify();
        Assert.Equal(new byte[] { 2, 1 }, t.Battle.GetSide(Player.P2).Order);
    }
}
