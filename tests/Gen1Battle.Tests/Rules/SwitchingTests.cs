// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Switching creatures.</summary>
public class SwitchingTests
{
    private static CreatureSetup[] Six(string species, string move) =>
        Enumerable.Range(0, 6).Select(_ => new CreatureSetup(species, move)).ToArray();

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: switching (order)")]
    [Source("core.asm:SwitchPlayerMon")]
    public void Switching_swaps_party_positions()
    {
        var t = new BattleTest(Six("Sparkmouse", "Flop"), Six("Leafling", "Flop"));
        t.Start();
        Side p1 = t.Battle.GetSide(Player.P1);
        Side p2 = t.Battle.GetSide(Player.P2);

        void Step(byte c1, byte c2, byte[] o1, byte[] o2)
        {
            Assert.Equal(BattleResult.Default, t.Battle.Update(Choice.Switch(c1), Choice.Switch(c2)));
            Assert.Equal(o1, p1.Order);
            Assert.Equal(o2, p2.Order);
        }

        Step(3, 2, [3, 2, 1, 4, 5, 6], [2, 1, 3, 4, 5, 6]);
        Step(5, 5, [5, 2, 1, 4, 3, 6], [5, 1, 3, 4, 2, 6]);
        Step(6, 3, [6, 2, 1, 4, 3, 5], [3, 1, 5, 4, 2, 6]);
        Step(3, 3, [1, 2, 6, 4, 3, 5], [5, 1, 3, 4, 2, 6]);
        Step(2, 4, [2, 1, 6, 4, 3, 5], [4, 1, 3, 5, 2, 6]);

        t.ExpectedLog.AddRange([t.Switched(P1(3)), t.Switched(P2(2)), new TurnEvent(7)]);
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(5), Choice.Switch(5)));
        Assert.Equal(new byte[] { 3, 1, 6, 4, 2, 5 }, p1.Order);
        Assert.Equal(new byte[] { 2, 1, 3, 5, 4, 6 }, p2.Order);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: switching (reset)")]
    [Source("core.asm:SwitchEnemyMon")]
    public void Switching_out_clears_boosts_and_volatiles_but_keeps_status()
    {
        var t = new BattleTest(
            [new("Spoonmind", "Flop")],
            [new("Emberpup", "Scratchy"), new("Shellkin", "Bump")]);
        t.Start();

        ActiveCreature p1 = t.Battle.GetSide(Player.P1).Active;
        p1.Volatiles.Reflect = true;

        Side side2 = t.Battle.GetSide(Player.P2);
        side2.LastUsedMove = Move("Scratchy");
        side2.Active.Boosts.Attack = 1;
        side2.Active.Volatiles.LightScreen = true;
        side2.Get(1).Status = Status.Paralysis;

        t.ExpectedLog.AddRange(
        [
            t.Switched(P2(2)),
            new MoveEvent(P1(1), Move("Flop"), P1(1)),
            new ActivateEvent(P1(1), ActivateReason.Splash),
            new TurnEvent(2),
        ]);

        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Switch(2)));
        Assert.True(p1.Volatiles.Reflect);

        Assert.Equal(default, side2.Active.Volatiles);
        Assert.Equal(default, side2.Active.Boosts);
        Assert.Equal(Status.None, side2.Get(1).Status);
        Assert.Equal(Status.Paralysis, side2.Get(2).Status);

        Assert.Equal(Move("Flop"), t.Battle.GetSide(Player.P1).LastUsedMove);
        Assert.Equal(0, side2.LastUsedMove);
        t.Verify();
    }

    // A switch is followed by the switching side's residual damage, so the burned creature that
    // comes in takes burn damage at once.
    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: switching (brn/par)")]
    [Source("core.asm:QuarterSpeedDueToParalysis")]
    [Source("core.asm:HalveAttackDueToBurn")]
    [Source("core.asm:HandlePoisonBurnLeechSeed")]
    public void Switching_in_applies_the_burn_and_paralysis_penalties()
    {
        var t = new BattleTest(
            [new("Sparkmouse", "Zap"), new("Leafling", "Bump") { Status = Status.Burn }],
            [new("Emberpup", "Scratchy"), new("Shellkin", "Bump") { Status = Status.Paralysis }]);

        t.ExpectedLog.Add(t.Switched(P1(2)));
        t.ExpectedCreature(P1(2)).Hp -= 18;
        t.ExpectedLog.Add(t.Damaged(P1(2), DamageReason.Burn));
        t.ExpectedLog.Add(t.Switched(P2(2)));
        t.ExpectedLog.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Switch(2)));

        Side p1 = t.Battle.GetSide(Player.P1);
        Assert.Equal(98, p1.Active.Stats.Attack);
        Assert.Equal(196, p1.Stored.Stats.Attack);
        Side p2 = t.Battle.GetSide(Player.P2);
        Assert.Equal(46, p2.Active.Stats.Speed);
        Assert.Equal(184, p2.Stored.Stats.Speed);
        t.Verify();
    }
}
