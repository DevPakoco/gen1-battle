// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Cartridge glitches with the last selected move and PP.</summary>
public class MoveSelectionGlitchTests
{
    private static readonly Choice Forced = Choice.Move(0);

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Freeze top move selection glitch")]
    [Source("core.asm:MainInBattleLoop")]
    public void Thawed_creature_uses_the_move_selected_last()
    {
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, LowProc, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit],
            [new("Drowsyshell", "Mind Crush", "Blank Mind", "Flop") { PP = [0, 32, 61] }, new("Sparrowpeck", "Beak Jab") { Level = 8 }],
            [new("Wishkit", "Snowstorm", "Blaze Blast")]);

        // The last selected move is Blank Mind when the creature is frozen.
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Snowstorm"), P1(1)));
        t.ExpectedLog.Add(new ResistedEvent(P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 50;
        t.ExpectedLog.Add(t.Damaged(P1(1)));
        t.ExpectedCreature(P1(1)).Status = Status.Freeze;
        t.ExpectedLog.Add(new StatusEvent(P1(1), Status.Freeze, StatusReason.None));
        t.ExpectedLog.Add(new CantEvent(P1(1), CantReason.Freeze));
        t.ExpectedLog.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));

        t.ExpectedLog.Add(t.Switched(P1(2)));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Blaze Blast"), P1(2)));
        t.ExpectedCreature(P1(2)).Hp = 0;
        t.ExpectedLog.Add(t.Damaged(P1(2)));
        t.ExpectedLog.Add(new FaintEvent(P1(2), true));
        Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Switch, ChoiceType.Pass), t.Update(Choice.Switch(2), Choice.Move(2)));

        t.ExpectedLog.Add(t.Switched(P1(1)));
        t.ExpectedLog.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Pass));

        // Still Blank Mind. The other Game Boy uses the move in the first slot instead (Mind Crush),
        // which is also the slot that loses PP.
        Assert.Equal(new[] { Choice.Move(0) }, t.Choices(Player.P1, ChoiceType.Move));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Blaze Blast"), P1(1)));
        t.ExpectedLog.Add(new ResistedEvent(P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 50;
        t.ExpectedLog.Add(t.Damaged(P1(1)));
        t.ExpectedLog.Add(new CureStatusEvent(P1(1), Status.Freeze, CureStatusReason.Message));
        t.ExpectedLog.Add(new FatalGlitchEvent(P1(1), FatalGlitch.ThawDesync));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Blank Mind"), P1(1)));
        t.ExpectedLog.Add(new BoostEvent(P1(1), BoostReason.Special, 2));
        t.ExpectedLog.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(0), Choice.Move(2)));
        Assert.Equal(63, t.Active(Player.P1).Moves[0].PP);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Defrost move forcing")]
    [Source("effects.asm:CheckDefrost")]
    public void Thawed_creature_can_use_the_move_of_the_one_it_replaced()
    {
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, LowProc, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit],
            [new("Pendulum", "Flop", "Frost Fist", "Ember Fist") { Level = 50 }],
            [new("Leafling", "Vine Lash") { Level = 6 }, new("Swirlfist", "Wave Crash", "Water Shot") { Level = 40 }]);

        // P2's last selected move becomes Vine Lash.
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        t.ExpectedLog.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Vine Lash"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 2;
        t.ExpectedLog.Add(t.Damaged(P1(1)));
        t.ExpectedLog.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));

        // Switching clears the last used move but not the last selected one.
        t.ExpectedLog.Add(t.Switched(P2(2)));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Frost Fist"), P2(2)));
        t.ExpectedLog.Add(new ResistedEvent(P2(2)));
        t.ExpectedCreature(P2(2)).Hp -= 23;
        t.ExpectedLog.Add(t.Damaged(P2(2)));
        t.ExpectedCreature(P2(2)).Status = Status.Freeze;
        t.ExpectedLog.Add(new StatusEvent(P2(2), Status.Freeze, StatusReason.None));
        t.ExpectedLog.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Switch(2)));

        // Thawed, the creature uses Vine Lash, which it doesn't know. The other Game Boy uses Wave Crash.
        Assert.Equal(new[] { Choice.Switch(2), Choice.Move(0) }, t.Choices(Player.P2, ChoiceType.Move));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Ember Fist"), P2(2)));
        t.ExpectedLog.Add(new ResistedEvent(P2(2)));
        t.ExpectedCreature(P2(2)).Hp -= 23;
        t.ExpectedLog.Add(t.Damaged(P2(2)));
        t.ExpectedLog.Add(new CureStatusEvent(P2(2), Status.Freeze, CureStatusReason.Message));
        t.ExpectedLog.Add(new FatalGlitchEvent(P2(2), FatalGlitch.ThawDesync));
        t.ExpectedLog.Add(new MoveEvent(P2(2), Move("Vine Lash"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 7;
        t.ExpectedLog.Add(t.Damaged(P1(1)));
        t.ExpectedLog.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(3), Choice.Move(0)));
        t.Verify();
    }

    [Fact]
    public void Thawed_creature_does_nothing_if_no_move_was_ever_selected()
    {
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit],
            [new("Pendulum", "Ember Fist") { Level = 50 }],
            [new("Swirlfist", "Wave Crash") { Level = 40, Status = Status.Freeze }]);

        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Ember Fist"), P2(1)));
        t.ExpectedLog.Add(new ResistedEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 23;
        t.ExpectedLog.Add(t.Damaged(P2(1)));
        t.ExpectedLog.Add(new CureStatusEvent(P2(1), Status.Freeze, CureStatusReason.Message));
        t.ExpectedLog.Add(new FatalGlitchEvent(P2(1), FatalGlitch.ThawWithoutMove));
        t.ExpectedLog.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(0)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Struggle bypassing / Switch PP underflow")]
    public void Struggle_bypassing_Switch_PP_underflow()
    {
        // https://pkmn.cc/bulba-glitch-1#Struggle_bypassing
        // https://glitchcity.wiki/Switch_PP_underflow_glitch
        const byte MIN_WRAP = 0;
        // Regular
        {
            var t = new BattleTest(
                [MIN_WRAP, NoCrit, MinDamage, Hit, MIN_WRAP, NoCrit, MinDamage, Hit],
                [new("Bellmaw", "Coil", "Vine Lash"), new("Pupseal", "Fizz")],
                [new("Spoonling", "Flop"), new("Mimewall", "Flop")]);
            var log = t.ExpectedLog;
            t.ActualAt(P1(1)).Moves[0].PP = 1;
            log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
            log.Add(new MoveEvent(P1(1), Move("Coil"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 22;
            log.Add(t.Damaged(P2(1)));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(0, t.ActualAt(P1(1)).Moves[0].PP);
            Assert.Equal([Choice.Switch(2), Forced], t.Choices(Player.P1));
            log.Add(t.Switched(P2(2)));
            log.Add(new MoveEvent(P1(1), Move("Coil"), P2(2)));
            t.ExpectedCreature(P2(2)).Hp -= 16;
            log.Add(t.Damaged(P2(2)));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Switch(2)));
            Assert.Equal(63, t.ActualAt(P1(1)).Moves[0].PP);
            t.Verify();
        }
        // via Metronome
        {
            byte wrap = Move("Coil");
            byte swift = Move("Star Shot");
            var t = new BattleTest(
                [wrap, MIN_WRAP, NoCrit, MinDamage, Hit, swift, NoCrit, MinDamage],
                [new("Bellmaw", "Wag Finger", "Vine Lash"), new("Pupseal", "Fizz")],
                [new("Spoonling", "Flop"), new("Mimewall", "Flop")]);
            var log = t.ExpectedLog;
            t.ActualAt(P1(1)).Moves[0].PP = 1;
            log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
            log.Add(new MoveEvent(P1(1), Move("Wag Finger"), P1(1)));
            log.Add(new MoveEvent(P1(1), Move("Coil"), P2(1), Move("Wag Finger")));
            t.ExpectedCreature(P2(1)).Hp -= 22;
            log.Add(t.Damaged(P2(1)));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(0, t.ActualAt(P1(1)).Moves[0].PP);
            Assert.Equal([Choice.Switch(2), Forced], t.Choices(Player.P1));
            log.Add(t.Switched(P2(2)));
            log.Add(new MoveEvent(P1(1), Move("Wag Finger"), P1(1)));
            log.Add(new MoveEvent(P1(1), Move("Star Shot"), P2(2), Move("Wag Finger")));
            t.ExpectedCreature(P2(2)).Hp -= 59;
            log.Add(t.Damaged(P2(2)));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Switch(2)));
            Assert.Equal(63, t.ActualAt(P1(1)).Moves[0].PP);
            t.Verify();
        }
    }
}
