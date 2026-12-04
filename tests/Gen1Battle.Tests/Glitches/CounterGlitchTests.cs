// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Cartridge glitches with Counter.</summary>
public class CounterGlitchTests
{
    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Counter + Substitute bug")]
    public void Counter_Substitute_bug()
    {
        // https://www.youtube.com/watch?v=_cEVqYFoBhE
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, NoCrit, Hit],
            [new("Napbelly", "Mirror Wall", "Belly Flop")],
            [new("Puffnurse", "Decoy", "Payback")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Substitute));
        t.ExpectedCreature(P2(1)).Hp -= 175;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P1(1), Move("Mirror Wall"), P1(1)));
        log.Add(new StartEvent(P1(1), StartReason.Reflect));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        log.Add(new MoveEvent(P1(1), Move("Belly Flop"), P2(1)));
        log.Add(new EndEvent(P2(1), EndReason.Substitute));
        log.Add(new MoveEvent(P2(1), Move("Payback"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp = 0;
        log.Add(t.Damaged(P1(1)));
        log.Add(new FaintEvent(P1(1), false));
        log.Add(new WinEvent(Player.P2));
        Assert.Equal(BattleResult.Lose, t.Update(Choice.Move(2), Choice.Move(2)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Simultaneous Counter bug")]
    public void Simultaneous_Counter_bug()
    {
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, NoCrit, NoCrit],
            [new("Boulderhog", "Heave"), new("Puffnurse", "Payback")],
            [new("Bullhorn", "Heave"), new("Napbelly", "Payback")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P2(1), Move("Heave"), P1(1)));
        log.Add(new ResistedEvent(P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 35;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Heave"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 63;
        log.Add(t.Damaged(P2(1)));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        // (255/256) ** 2 * (201/256) * (234/256) * (1/39) ** 2
        log.Add(t.Switched(P1(2)));
        log.Add(t.Switched(P2(2)));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Switch(2)));
        // pkmn expects a desync, but the cartridge makes Counter fail whenever the foe selected it too.
        log.Add(new MoveEvent(P1(2), Move("Payback"), P2(2)));
        log.Add(new FailEvent(P1(2), FailReason.None));
        log.Add(new MoveEvent(P2(2), Move("Payback"), P1(2)));
        log.Add(new FailEvent(P2(2), FailReason.None));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        // (255/256) * (255/256)
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Counter + sleep = Desync Clause Mod bug")]
    public void Counter_sleep_Desync_Clause_Mod_bug()
    {
        const byte SLP_8 = 255;
        var t = new BattleTest(
            [Hit, Hit, SLP_8, NoCrit, NoCrit, MinDamage, Hit, NoCrit, Hit],
            [new("Spoonmind", "Body Toss", "Mind Crush"), new("Napbelly", "Belly Flop")],
            [new("Puffnurse", "Lullaby", "Egg Mend", "Payback")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Body Toss"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 100;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Lullaby"), P1(1)));
        t.ExpectedCreature(P1(1)).Status = Status.Sleep(7);
        log.Add(new StatusEvent(P1(1), t.ExpectedCreature(P1(1)).Status, StatusReason.From, Move("Lullaby")));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        log.Add(t.Switched(P1(2)));
        log.Add(new MoveEvent(P2(1), Move("Payback"), P1(2)));
        log.Add(new FailEvent(P2(1), FailReason.None));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Move(3)));
        log.Add(new MoveEvent(P2(1), Move("Egg Mend"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp += 100;
        log.Add(t.Healed(P2(1)));
        log.Add(new MoveEvent(P1(2), Move("Belly Flop"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 268;
        log.Add(t.Damaged(P2(1)));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        log.Add(t.Switched(P1(1)));
        log.Add(new MoveEvent(P2(1), Move("Egg Mend"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp += 268;
        log.Add(t.Healed(P2(1)));
        log.Add(new TurnEvent(5));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Move(2)));
        log.Add(new CantEvent(P1(1), CantReason.Sleep));
        t.ExpectedCreature(P1(1)).Status -= 1;
        log.Add(new MoveEvent(P2(1), Move("Payback"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp = 0;
        log.Add(t.Damaged(P1(1)));
        log.Add(new FaintEvent(P1(1), true));
        // Choice made while sleeping should not have been saved (and lead to a desync) as
        // on the cartridge no opportunity is given for choosing a move while sleeping
        BattleResult result = new BattleResult(ResultType.None, ChoiceType.Switch, ChoiceType.Pass);
        Assert.Equal(result, t.Update(Choice.Move(0), Choice.Move(3)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Counter via Metronome bug")]
    public void Counter_via_Metronome_bug()
    {
        byte counter = Move("Payback");
        // Counter first
        {
            var t = new BattleTest(
                [Hit, counter, NoCrit, Hit],
                [new("Napbelly", "Body Toss")],
                [new("Puffnurse", "Flop", "Wag Finger")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
            log.Add(new MoveEvent(P1(1), Move("Body Toss"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 100;
            log.Add(t.Damaged(P2(1)));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            log.Add(new MoveEvent(P2(1), Move("Wag Finger"), P2(1)));
            log.Add(new MoveEvent(P2(1), Move("Payback"), P1(1), Move("Wag Finger")));
            log.Add(new FailEvent(P2(1), FailReason.None));
            log.Add(new MoveEvent(P1(1), Move("Body Toss"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 100;
            log.Add(t.Damaged(P2(1)));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
            t.Verify();
        }
        // Counter second
        {
            var t = new BattleTest(
                [Hit, counter, NoCrit],
                [new("Spoonmind", "Body Toss")],
                [new("Puffnurse", "Wag Finger")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Body Toss"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 100;
            log.Add(t.Damaged(P2(1)));
            log.Add(new MoveEvent(P2(1), Move("Wag Finger"), P2(1)));
            log.Add(new MoveEvent(P2(1), Move("Payback"), P1(1), Move("Wag Finger")));
            log.Add(new FailEvent(P2(1), FailReason.None));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            t.Verify();
        }
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Counter glitches")]
    public void Counter_glitches()
    {
        // https://pkmn.cc/bulba-glitch-1#Counter_glitches
        // https://glitchcity.wiki/Counter_glitches_(Generation_I)
        // https://www.youtube.com/watch?v=ftTalHMjPRY
        const byte PAR_CAN = 255;
        const byte PAR_CANT = 0;
        // self-Counter
        {
            var t = new BattleTest(
                [Hit, PAR_CAN, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, PAR_CANT, NoCrit, Hit],
                [new("Voltfox", "Quickstep", "Bump")],
                [new("Puffnurse", "Static Pulse", "Deep Sip", "Payback") { Level = 80 }]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Quickstep"), P1(1)));
            log.Add(new BoostEvent(P1(1), BoostReason.Speed, 2));
            log.Add(new MoveEvent(P2(1), Move("Static Pulse"), P1(1)));
            t.ExpectedCreature(P1(1)).Status = Status.Paralysis;
            log.Add(new StatusEvent(P1(1), t.ExpectedCreature(P1(1)).Status, StatusReason.None));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            log.Add(new MoveEvent(P1(1), Move("Bump"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 67;
            log.Add(t.Damaged(P2(1)));
            log.Add(new MoveEvent(P2(1), Move("Deep Sip"), P1(1)));
            t.ExpectedCreature(P1(1)).Hp -= 19;
            log.Add(t.Damaged(P1(1)));
            t.ExpectedCreature(P2(1)).Hp += 9;
            log.Add(t.Healed(P2(1), HealReason.Drain, P1(1)));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
            // (3/4) * (242/256) * (255/256) * (191/256) * (231/256) * (1/39) ** 2
            log.Add(new CantEvent(P1(1), CantReason.Paralysis));
            log.Add(new MoveEvent(P2(1), Move("Payback"), P1(1)));
            t.ExpectedCreature(P1(1)).Hp -= 2 * 9;
            log.Add(t.Damaged(P1(1)));
            log.Add(new TurnEvent(4));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(3)));
            t.Verify();
        }
        // Desync
        {
            var t = new BattleTest(
                [Hit, PAR_CAN, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, PAR_CANT, NoCrit, Hit],
                [new("Voltfox", "Quickstep", "Bump")],
                [new("Puffnurse", "Static Pulse", "Deep Sip", "Payback") { Level = 80 }]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Quickstep"), P1(1)));
            log.Add(new BoostEvent(P1(1), BoostReason.Speed, 2));
            log.Add(new MoveEvent(P2(1), Move("Static Pulse"), P1(1)));
            t.ExpectedCreature(P1(1)).Status = Status.Paralysis;
            log.Add(new StatusEvent(P1(1), t.ExpectedCreature(P1(1)).Status, StatusReason.None));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            log.Add(new MoveEvent(P1(1), Move("Bump"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 67;
            log.Add(t.Damaged(P2(1)));
            log.Add(new MoveEvent(P2(1), Move("Deep Sip"), P1(1)));
            t.ExpectedCreature(P1(1)).Hp -= 19;
            log.Add(t.Damaged(P1(1)));
            t.ExpectedCreature(P2(1)).Hp += 9;
            log.Add(t.Healed(P2(1), HealReason.Drain, P1(1)));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
            // (3/4) * (242/256) * (255/256) * (191/256) * (231/256) * (1/39) ** 2
            log.Add(new CantEvent(P1(1), CantReason.Paralysis));
            log.Add(new MoveEvent(P2(1), Move("Payback"), P1(1)));
            log.Add(new FatalGlitchEvent(P2(1), FatalGlitch.CounterDesync));
            t.ExpectedCreature(P1(1)).Hp -= 2 * 9;
            log.Add(t.Damaged(P1(1)));
            log.Add(new TurnEvent(4));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(3)));
            // (1/4) * (255/256) vs. (1/4)
            t.Verify();
        }
    }
}
