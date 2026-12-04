// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Turn order, PP and the turn counter.</summary>
public class TurnTests
{
    private static readonly Choice Forced = Choice.Move(0);

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: turn order (priority)")]
    [Source("core.asm:MainInBattleLoop")]
    public void Turn_order_priority()
    {
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, NoCrit, Hit],
            [new("Gnawrat", "Bump", "Quick Jab", "Payback")],
            [new("Puffnurse", "Bump", "Quick Jab", "Payback")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Bump"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 91;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Bump"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 20;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(2));
        // Gnawrat > Puffnurse
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        // (242/256) ** 2 * (208/256) * (231/256) * (1/39) ** 2
        log.Add(new MoveEvent(P2(1), Move("Quick Jab"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 22;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Bump"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 91;
        log.Add(t.Damaged(P2(1)));
        log.Add(new TurnEvent(3));
        // Puffnurse > Gnawrat
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        // (255/256) * (242/256) * (208/256) * (231/256) * (1/39) ** 2
        log.Add(new MoveEvent(P1(1), Move("Quick Jab"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 104;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Quick Jab"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 22;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(4));
        // Gnawrat > Puffnurse
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        // (255/256) ** 2 * (208/256) * (231/256) * (1/39) ** 2
        log.Add(new MoveEvent(P2(1), Move("Bump"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 20;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Payback"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 40;
        log.Add(t.Damaged(P2(1)));
        log.Add(new TurnEvent(5));
        // Puffnurse > Gnawrat
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(3), Choice.Move(1)));
        // (242/256) * (255/256) * (231/256) * (1/39)
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: turn order (basic speed tie)")]
    public void Turn_order_basic_speed_tie()
    {
        const byte TIE_1 = 0;
        // Start
        {
            var t = new BattleTest(
                [],
                [new("Bullhorn", "Overload Beam")],
                [new("Bullhorn", "Overload Beam")]);
            var log = t.ExpectedLog;
            t.Start();
            t.Verify();
        }
        // Move vs. Move
        {
            var t = new BattleTest(
                [TIE_1, NoCrit, MinDamage, Hit, NoCrit, MaxDamage, Hit],
                [new("Bullhorn", "Overload Beam")],
                [new("Bullhorn", "Overload Beam")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Overload Beam"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 166;
            log.Add(t.Damaged(P2(1)));
            log.Add(new MustRechargeEvent(P1(1)));
            log.Add(new MoveEvent(P2(1), Move("Overload Beam"), P1(1)));
            t.ExpectedCreature(P1(1)).Hp -= 196;
            log.Add(t.Damaged(P1(1)));
            log.Add(new MustRechargeEvent(P2(1)));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            // 1/2 * (229/256) ** 2 * (201/256) ** 2 * (1/39) ** 2
            t.Verify();
        }
        // Faint vs. Pass
        {
            var t = new BattleTest(
                [TIE_1, NoCrit, MinDamage, Hit, Crit, MaxDamage, Hit],
                [new("Bullhorn", "Overload Beam"), new("Bullhorn", "Overload Beam")],
                [new("Bullhorn", "Overload Beam")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Overload Beam"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 166;
            log.Add(t.Damaged(P2(1)));
            log.Add(new MustRechargeEvent(P1(1)));
            log.Add(new MoveEvent(P2(1), Move("Overload Beam"), P1(1)));
            log.Add(new CritEvent(P1(1)));
            t.ExpectedCreature(P1(1)).Hp = 0;
            log.Add(t.Damaged(P1(1)));
            log.Add(new FaintEvent(P1(1), true));
            Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Switch, ChoiceType.Pass), t.Update(Choice.Move(1), Choice.Move(1)));
            // 1/2 * (229/256) ** 2 * (201/256) * (55/256) * (1/39) ** 2
            log.Add(t.Switched(P1(2)));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Pass));
            t.Verify();
        }
        // Switch vs. Switch
        {
            var t = new BattleTest(
                [],
                [new("Voltwing", "Drill Beak"), new("Trioplume", "Horn Barrage")],
                [new("Boltmouse", "Thunder Strike"), new("Wishkit", "Mind Crush")]);
            var log = t.ExpectedLog;
            log.Add(t.Switched(P1(2)));
            log.Add(t.Switched(P2(2)));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Switch(2)));
            t.Verify();
        }
        // Move vs. Switch
        {
            var t = new BattleTest(
                [NoCrit, MinDamage, Hit],
                [new("Bullhorn", "Overload Beam"), new("Starfin", "Wave Crash")],
                [new("Bullhorn", "Overload Beam"), new("Spoonmind", "Mind Crush")]);
            var log = t.ExpectedLog;
            log.Add(t.Switched(P2(2)));
            log.Add(new MoveEvent(P1(1), Move("Overload Beam"), P2(2)));
            t.ExpectedCreature(P2(2)).Hp -= 255;
            log.Add(t.Damaged(P2(2)));
            log.Add(new MustRechargeEvent(P1(1)));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Switch(2)));
            t.Verify();
        }
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: turn order (complex speed tie)")]
    public void Turn_order_complex_speed_tie()
    {
        const byte TIE_1 = 0;
        const byte TIE_2 = 255;
        {
            byte fly = Move("Soar");
            byte dig = Move("Burrow");
            byte swift = Move("Star Shot");
            byte petal_dance = Move("Petal Storm");
            const byte THRASH_3 = 0;
            var t = new BattleTest(
                [TIE_2, fly, dig, TIE_1, NoCrit, MinDamage, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, swift, NoCrit, MinDamage, petal_dance, THRASH_3, NoCrit, MinDamage, Hit],
                [new("Moonbell", "Wag Finger", "Quick Jab")],
                [new("Moonbell", "Wag Finger"), new("Leekwing", "Wag Finger")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P2(1), Move("Wag Finger"), P2(1)));
            log.Add(new MoveEvent(P2(1), Move("Soar"), default, Move("Wag Finger")));
            log.Add(new LastStillEvent());
            log.Add(new PrepareEvent(P2(1), Move("Soar")));
            log.Add(new MoveEvent(P1(1), Move("Wag Finger"), P1(1)));
            log.Add(new MoveEvent(P1(1), Move("Burrow"), default, Move("Wag Finger")));
            log.Add(new LastStillEvent());
            log.Add(new PrepareEvent(P1(1), Move("Burrow")));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            log.Add(new MoveEvent(P1(1), Move("Burrow"), P2(1)));
            log.Add(new LastMissEvent());
            log.Add(new MissEvent(P1(1)));
            log.Add(new MoveEvent(P2(1), Move("Soar"), P1(1)));
            t.ExpectedCreature(P1(1)).Hp -= 50;
            log.Add(t.Damaged(P1(1)));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Forced, Forced));
            log.Add(new MoveEvent(P1(1), Move("Quick Jab"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 43;
            log.Add(t.Damaged(P2(1)));
            log.Add(new MoveEvent(P2(1), Move("Wag Finger"), P2(1)));
            log.Add(new MoveEvent(P2(1), Move("Star Shot"), P1(1), Move("Wag Finger")));
            t.ExpectedCreature(P1(1)).Hp -= 64;
            log.Add(t.Damaged(P1(1)));
            log.Add(new TurnEvent(4));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
            // (1/163) * (255/256) * (226/256) ** 2 * (1/39) ** 2
            log.Add(t.Switched(P2(2)));
            log.Add(new MoveEvent(P1(1), Move("Wag Finger"), P1(1)));
            log.Add(new MoveEvent(P1(1), Move("Petal Storm"), P2(2), Move("Wag Finger")));
            log.Add(new ResistedEvent(P2(2)));
            t.ExpectedCreature(P2(2)).Hp -= 32;
            log.Add(t.Damaged(P2(2)));
            log.Add(new TurnEvent(5));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Switch(2)));
            t.Verify();
        }
        // beforeTurnMove
        {
            var t = new BattleTest(
                [TIE_1, NoCrit, NoCrit],
                [new("Puffnurse", "Payback")],
                [new("Puffnurse", "Payback")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Payback"), P2(1)));
            log.Add(new FailEvent(P1(1), FailReason.None));
            log.Add(new MoveEvent(P2(1), Move("Payback"), P1(1)));
            log.Add(new FailEvent(P2(1), FailReason.None));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            // (1/2) * (255/256) * (255/256)
            t.Verify();
        }
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: turn order (switch vs. move)")]
    public void Switch_goes_before_Quick_Attack()
    {
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit],
            [new("Gnawrat", "Quick Jab"), new("Squeakrat", "Quick Jab")],
            [new("Ninefox", "Quick Jab"), new("Kitfox", "Quick Jab")]);

        t.ExpectedLog.Add(t.Switched(P2(2)));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Quick Jab"), P2(2)));
        t.ExpectedCreature(P2(2)).Hp -= 64;
        t.ExpectedLog.Add(t.Damaged(P2(2)));
        t.ExpectedLog.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Switch(2)));

        t.ExpectedLog.Add(t.Switched(P1(2)));
        t.ExpectedLog.Add(new MoveEvent(P2(2), Move("Quick Jab"), P1(2)));
        t.ExpectedCreature(P1(2)).Hp -= 32;
        t.ExpectedLog.Add(t.Damaged(P1(2)));
        t.ExpectedLog.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Move(1)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: PP deduction")]
    [Source("decrement_pp.asm:DecrementPP")]
    public void PP_deduction()
    {
        var t = new BattleTest(
            [],
            [new("Spoonmind", "Blink")],
            [new("Psyling", "Blink")]);
        var log = t.ExpectedLog;
        t.Start();
        Assert.Equal(32, t.Active(Player.P1).Moves[0].PP);
        Assert.Equal(32, t.ActualAt(P1(1)).Moves[0].PP);
        Assert.Equal(32, t.Active(Player.P2).Moves[0].PP);
        Assert.Equal(32, t.ActualAt(P2(1)).Moves[0].PP);
        Assert.Equal(BattleResult.Default, t.Battle.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(31, t.Active(Player.P1).Moves[0].PP);
        Assert.Equal(31, t.ActualAt(P1(1)).Moves[0].PP);
        Assert.Equal(31, t.Active(Player.P2).Moves[0].PP);
        Assert.Equal(31, t.ActualAt(P2(1)).Moves[0].PP);
        Assert.Equal(BattleResult.Default, t.Battle.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(30, t.Active(Player.P1).Moves[0].PP);
        Assert.Equal(30, t.ActualAt(P1(1)).Moves[0].PP);
        Assert.Equal(30, t.Active(Player.P2).Moves[0].PP);
        Assert.Equal(30, t.ActualAt(P2(1)).Moves[0].PP);
    }

    // The cartridge's turn counter is 16 bits; pkmn (cartridge mode) ends the battle with an error
    // when it would overflow.
    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: end turn (turn limit)")]
    public void Turn_counter_overflow_is_an_error()
    {
        var t = new BattleTest(
            [new("Leafling", "Bump") { Hp = 1 }, new("Emberpup", "Scratchy")],
            [new("Shellkin", "Bump") { Hp = 1 }, new("Sparkmouse", "Zap")]);
        t.Start();
        for (int i = 1; i < ushort.MaxValue - 1; i++)
        {
            Assert.Equal(BattleResult.Default, t.Battle.Update(Choice.Switch(2), Choice.Switch(2)));
        }

        Assert.Equal(ushort.MaxValue - 1, t.Battle.Turn);

        t.ExpectedLog.AddRange([t.Switched(P1(1)), t.Switched(P2(1))]);
        Assert.Equal(BattleResult.Error, t.Update(Choice.Switch(2), Choice.Switch(2)));
        Assert.Equal(ushort.MaxValue, t.Battle.Turn);
        t.Verify();
    }
}
