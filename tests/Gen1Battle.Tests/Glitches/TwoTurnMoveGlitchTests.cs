// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Cartridge glitches with Fly, Dig and other two-turn moves.</summary>
public class TwoTurnMoveGlitchTests
{
    private static readonly Choice Forced = Choice.Move(0);

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Charge + Sleep bug")]
    public void Charge_Sleep_bug()
    {
        const byte SLP_1 = 1;
        var t = new BattleTest(
            [Hit, SLP_1, NoCrit, MinDamage, Hit],
            [new("Bloomback", "Sun Ray", "Bump")],
            [new("Napbelly", "Lull Kiss", "Flop")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Sun Ray"), default));
        log.Add(new LastStillEvent());
        log.Add(new PrepareEvent(P1(1), Move("Sun Ray")));
        log.Add(new MoveEvent(P2(1), Move("Lull Kiss"), P1(1)));
        t.ExpectedCreature(P1(1)).Status = Status.Sleep(1);
        log.Add(new StatusEvent(P1(1), t.ExpectedCreature(P1(1)).Status, StatusReason.From, Move("Lull Kiss")));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal([Forced], t.Choices(Player.P1));
        log.Add(new CureStatusEvent(P1(1), t.ExpectedCreature(P1(1)).Status, CureStatusReason.Message));
        t.ExpectedCreature(P1(1)).Status = 0;
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(2)));
        // The charging move should be forced and should execute instead of preparing again
        Assert.Equal([Forced], t.Choices(Player.P1));
        log.Add(new MoveEvent(P1(1), Move("Sun Ray"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 168;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(2)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Explosion invulnerability bug")]
    public void Explosion_invulnerability_bug()
    {
        var t = new BattleTest(
            [NoCrit, MinDamage],
            [new("Tripledig", "Burrow")],
            [new("Boulderhog", "Big Bang")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Burrow"), default));
        log.Add(new LastStillEvent());
        log.Add(new PrepareEvent(P1(1), Move("Burrow")));
        log.Add(new MoveEvent(P2(1), Move("Big Bang"), P1(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp = 0;
        log.Add(new FaintEvent(P2(1), false));
        log.Add(new WinEvent(Player.P1));
        Assert.Equal(BattleResult.Win, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Invulnerability glitch")]
    public void Invulnerability_glitch()
    {
        // https://pkmn.cc/bulba-glitch-1#Invulnerability_glitch
        // https://glitchcity.wiki/Invulnerability_glitch
        const byte PAR_CAN = 255;
        const byte PAR_CANT = 0;
        var t = new BattleTest(
            [Hit, PAR_CAN, NoCrit, MinDamage, PAR_CANT, NoCrit, MinDamage, PAR_CAN, NoCrit, MinDamage, PAR_CAN, NoCrit, MinDamage, PAR_CAN, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit],
            [new("Hookbeak", "Quickstep", "Soar")],
            [new("Sparkmouse", "Static Pulse", "Zap", "Star Shot") { Level = 50 }]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Quickstep"), P1(1)));
        log.Add(new BoostEvent(P1(1), BoostReason.Speed, 2));
        log.Add(new MoveEvent(P2(1), Move("Static Pulse"), P1(1)));
        t.ExpectedCreature(P1(1)).Status = Status.Paralysis;
        log.Add(new StatusEvent(P1(1), t.ExpectedCreature(P1(1)).Status, StatusReason.None));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(t.ExpectedCreature(P1(1)).Status, t.ActualAt(P1(1)).Status);
        log.Add(new MoveEvent(P1(1), Move("Soar"), default));
        log.Add(new LastStillEvent());
        log.Add(new PrepareEvent(P1(1), Move("Soar")));
        log.Add(new MoveEvent(P2(1), Move("Zap"), P1(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P2(1)));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        log.Add(new CantEvent(P1(1), CantReason.Paralysis));
        log.Add(new MoveEvent(P2(1), Move("Zap"), P1(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P2(1)));
        log.Add(new TurnEvent(4));
        // After Fly is interrupted by Paralysis, Invulnerability should be preserved
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(2)));
        log.Add(new MoveEvent(P1(1), Move("Quickstep"), P1(1)));
        log.Add(new BoostEvent(P1(1), BoostReason.Speed, 2));
        log.Add(new MoveEvent(P2(1), Move("Star Shot"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 11;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(5));
        // Swift should still be able to hit
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(3)));
        log.Add(new MoveEvent(P1(1), Move("Soar"), default));
        log.Add(new LastStillEvent());
        log.Add(new PrepareEvent(P1(1), Move("Soar")));
        log.Add(new MoveEvent(P2(1), Move("Zap"), P1(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P2(1)));
        log.Add(new TurnEvent(6));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        log.Add(new MoveEvent(P1(1), Move("Soar"), P2(1)));
        log.Add(new ResistedEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 130;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Zap"), P1(1)));
        log.Add(new SuperEffectiveEvent(P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 25;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(7));
        // Successfully completing Fly removes Invulnerability
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(2)));
        // (3/4) * (242/256) * (255/256) * (206/256) * (211/256) * (1/39) ** 2
        t.Verify();
    }
}
