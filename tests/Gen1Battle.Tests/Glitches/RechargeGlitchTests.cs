// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Cartridge glitches with Hyper Beam and its recharge.</summary>
public class RechargeGlitchTests
{
    private static readonly Choice Forced = Choice.Move(0);

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Hyper Beam + Substitute bug")]
    public void Hyper_Beam_Substitute_bug()
    {
        var t = new BattleTest(
            [NoCrit, MaxDamage, Hit],
            [new("Psyling", "Overload Beam")],
            [new("Voltfox", "Decoy", "Flop")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Substitute));
        t.ExpectedCreature(P2(1)).Hp -= 83;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P1(1), Move("Overload Beam"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Substitute));
        log.Add(new MustRechargeEvent(P1(1)));
        log.Add(new TurnEvent(2));
        // Should require recharge if it doesn't knock out the Substitute
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new CantEvent(P1(1), CantReason.Recharge));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(2)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Hyper Beam + Freeze permanent helplessness")]
    public void Hyper_Beam_Freeze_permanent_helplessness()
    {
        // https://pkmn.cc/bulba-glitch-1#Hyper_Beam_.2B_Freeze_permanent_helplessness
        // https://glitchcity.wiki/Haze_glitch
        // https://www.youtube.com/watch?v=gXQlct-DvVg
        const byte FRZ = 25;
        const byte NO_BRN = 26;
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, FRZ, NoCrit, MinDamage, Hit, NO_BRN, NoCrit, MinDamage, Hit, NO_BRN],
            [new("Puffnurse", "Overload Beam", "Egg Mend"), new("Cannonshell", "Torrent")],
            [new("Ferryback", "Snowstorm", "Fog") { Level = 56 }, new("Blazewing", "Flame Jet")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Overload Beam"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 120;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MustRechargeEvent(P1(1)));
        log.Add(new MoveEvent(P2(1), Move("Snowstorm"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 39;
        log.Add(t.Damaged(P1(1)));
        t.ExpectedCreature(P1(1)).Status = Status.Freeze;
        log.Add(new StatusEvent(P1(1), t.ExpectedCreature(P1(1)).Status, StatusReason.None));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        // (229/256) ** 2 (231/256) * (226/256) * (1/39) ** 2 * (26/256)
        Assert.Equal(t.ExpectedCreature(P1(1)).Status, t.ActualAt(P1(1)).Status);
        Assert.Equal([Forced], t.Choices(Player.P1));
        log.Add(new CantEvent(P1(1), CantReason.Freeze));
        log.Add(new MoveEvent(P2(1), Move("Fog"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Haze));
        log.Add(new ClearAllBoostEvent());
        log.Add(new CureStatusEvent(P1(1), t.ExpectedCreature(P1(1)).Status, CureStatusReason.Silent));
        t.ExpectedCreature(P1(1)).Status = 0;
        log.Add(new TurnEvent(3));
        // After thawing Puffnurse should still be stuck recharging
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(2)));
        Assert.Equal(t.ExpectedCreature(P1(1)).Status, t.ActualAt(P1(1)).Status);
        Assert.Equal([Forced], t.Choices(Player.P1));
        log.Add(t.Switched(P2(2)));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Switch(2)));
        Assert.Equal([Choice.Move(0)], t.Choices(Player.P1));
        log.Add(new MoveEvent(P2(2), Move("Flame Jet"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 90;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(5));
        // Using a Fire-type move after should do nothing to fix the problem
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(1)));
        // (255/256) * (206/256) * (230/256) * (1/39)
        Assert.Equal([Choice.Move(0)], t.Choices(Player.P1));
        log.Add(new MoveEvent(P2(2), Move("Flame Jet"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 90;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(6));
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(1)));
        // (255/256) * (206/256) * (230/256) * (1/39)
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Hyper Beam + Sleep move glitch")]
    public void Hyper_Beam_Sleep_move_glitch()
    {
        // https://pkmn.cc/bulba-glitch-1#Hyper_Beam_.2B_Sleep_move_glitch
        // https://glitchcity.wiki/Hyper_Beam_sleep_move_glitch
        const byte SLP_2 = 2;
        const byte PROC = 0;
        var t = new BattleTest(
            [Hit, NoCrit, MinDamage, Hit, SLP_2, NoCrit, MinDamage, Hit, PROC, NoCrit, MinDamage, Miss],
            [new("Pendulum", "Bad Venom", "Swirl Eyes", "Flop", "Ember Fist")],
            [new("Napbelly", "Overload Beam")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Bad Venom"), P2(1)));
        t.ExpectedCreature(P2(1)).Status = Status.Poison;
        log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.None));
        log.Add(new MoveEvent(P2(1), Move("Overload Beam"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 217;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MustRechargeEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 32;
        log.Add(t.Damaged(P2(1), DamageReason.Poison));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(t.ExpectedCreature(P2(1)).Status, t.ActualAt(P2(1)).Status);
        Assert.True(t.Active(Player.P2).Volatiles.Toxic);
        Assert.Equal(1, t.Active(Player.P2).Volatiles.ToxicCounter);
        log.Add(new MoveEvent(P1(1), Move("Swirl Eyes"), P2(1)));
        t.ExpectedCreature(P2(1)).Status = Status.Sleep(2);
        log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.From, Move("Swirl Eyes")));
        t.ExpectedCreature(P2(1)).Status -= 1;
        log.Add(new CantEvent(P2(1), CantReason.Sleep));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Forced));
        Assert.Equal(t.ExpectedCreature(P2(1)).Status, t.ActualAt(P2(1)).Status);
        Assert.Equal(1, t.Active(Player.P2).Volatiles.ToxicCounter);
        log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        log.Add(new CureStatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, CureStatusReason.Message));
        t.ExpectedCreature(P2(1)).Status = 0;
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(3), Forced));
        Assert.Equal(t.ExpectedCreature(P2(1)).Status, t.ActualAt(P2(1)).Status);
        log.Add(new MoveEvent(P1(1), Move("Ember Fist"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 78;
        log.Add(t.Damaged(P2(1)));
        t.ExpectedCreature(P2(1)).Status = Status.Burn;
        log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.None));
        log.Add(new MoveEvent(P2(1), Move("Overload Beam"), P1(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 64;
        log.Add(t.Damaged(P2(1), DamageReason.Burn));
        log.Add(new TurnEvent(5));
        // The Toxic counter should be preserved
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(4), Choice.Move(1)));
        // (255/256) * (26/256) * (223/256) * (1/39) * (27/256)
        Assert.Equal(t.ExpectedCreature(P2(1)).Status, t.ActualAt(P2(1)).Status);
        Assert.True(t.Active(Player.P2).Volatiles.Toxic);
        Assert.Equal(2, t.Active(Player.P2).Volatiles.ToxicCounter);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Hyper Beam automatic selection glitch")]
    public void Hyper_Beam_automatic_selection_glitch()
    {
        // https://glitchcity.wiki/Hyper_Beam_automatic_selection_glitch
        const byte MIN_WRAP = 0;
        // Regular
        {
            var t = new BattleTest(
                [MIN_WRAP, NoCrit, MinDamage, Miss, NoCrit, MinDamage, Hit, MIN_WRAP, NoCrit, MinDamage, Miss, NoCrit, MinDamage, Hit],
                [new("Puffnurse", "Egg Mend", "Overload Beam")],
                [new("Jellet", "Coil")]);
            var log = t.ExpectedLog;
            t.ActualAt(P1(1)).Moves[1].PP = 1;
            log.Add(new MoveEvent(P2(1), Move("Coil"), P1(1)));
            log.Add(new LastMissEvent());
            log.Add(new MissEvent(P2(1)));
            log.Add(new MoveEvent(P1(1), Move("Overload Beam"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 105;
            log.Add(t.Damaged(P2(1)));
            log.Add(new MustRechargeEvent(P1(1)));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
            Assert.Equal(0, t.ActualAt(P1(1)).Moves[1].PP);
            log.Add(new MoveEvent(P2(1), Move("Coil"), P1(1)));
            log.Add(new LastMissEvent());
            log.Add(new MissEvent(P2(1)));
            log.Add(new MoveEvent(P1(1), Move("Overload Beam"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 105;
            log.Add(t.Damaged(P2(1)));
            log.Add(new MustRechargeEvent(P1(1)));
            log.Add(new TurnEvent(3));
            // Missing should cause Hyper Beam to be automatically selected and underflow
            Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(1)));
            Assert.Equal(63, t.ActualAt(P1(1)).Moves[1].PP);
            t.Verify();
        }
        // via Metronome
        {
            byte hyper_beam = Move("Overload Beam");
            var t = new BattleTest(
                [MIN_WRAP, NoCrit, MinDamage, Miss, hyper_beam, NoCrit, MinDamage, Hit, MIN_WRAP, NoCrit, MinDamage, Miss, NoCrit, MinDamage, Hit],
                [new("Puffnurse", "Egg Mend", "Wag Finger")],
                [new("Jellet", "Coil")]);
            var log = t.ExpectedLog;
            t.ActualAt(P1(1)).Moves[1].PP = 1;
            log.Add(new MoveEvent(P2(1), Move("Coil"), P1(1)));
            log.Add(new LastMissEvent());
            log.Add(new MissEvent(P2(1)));
            log.Add(new MoveEvent(P1(1), Move("Wag Finger"), P1(1)));
            log.Add(new MoveEvent(P1(1), Move("Overload Beam"), P2(1), Move("Wag Finger")));
            t.ExpectedCreature(P2(1)).Hp -= 105;
            log.Add(t.Damaged(P2(1)));
            log.Add(new MustRechargeEvent(P1(1)));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
            // (1/163) * (40/256) * (231/256) * (229/256) * (1/39)
            Assert.Equal(0, t.ActualAt(P1(1)).Moves[1].PP);
            log.Add(new MoveEvent(P2(1), Move("Coil"), P1(1)));
            log.Add(new LastMissEvent());
            log.Add(new MissEvent(P2(1)));
            log.Add(new MoveEvent(P1(1), Move("Overload Beam"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 105;
            log.Add(t.Damaged(P2(1)));
            log.Add(new MustRechargeEvent(P1(1)));
            log.Add(new TurnEvent(3));
            // Missing should cause Hyper Beam to be automatically selected and underflow
            Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(1)));
            Assert.Equal(63, t.ActualAt(P1(1)).Moves[1].PP);
            t.Verify();
        }
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Mirror Move recharge bug")]
    public void Mirror_Move_recharge_bug()
    {
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, NoCrit, MaxDamage, Hit],
            [new("Spoonling", "Overload Beam"), new("Haunthand", "Flop")],
            [new("Crestwing", "Parrot", "Breeze")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Overload Beam"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 74;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MustRechargeEvent(P1(1)));
        log.Add(new MoveEvent(P2(1), Move("Parrot"), P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Overload Beam"), P1(1), Move("Parrot")));
        t.ExpectedCreature(P1(1)).Hp = 0;
        log.Add(t.Damaged(P1(1)));
        log.Add(new FaintEvent(P1(1), true));
        Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Switch, ChoiceType.Pass), t.Update(Choice.Move(1), Choice.Move(1)));
        // (229/256) ** 2 * (204/256) * (211/256) * (1/39) ** 2
        log.Add(t.Switched(P1(2)));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Pass));
        // Mirror Move should not apply Hyper Beam recharge upon KOing a creature
        Assert.Equal([Choice.Move(1), Choice.Move(2)], t.Choices(Player.P2));
        log.Add(new MoveEvent(P1(2), Move("Flop"), P1(2)));
        log.Add(new ActivateEvent(P1(2), ActivateReason.Splash));
        log.Add(new MoveEvent(P2(1), Move("Parrot"), P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1), Move("Parrot")));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal([Choice.Move(1), Choice.Move(2)], t.Choices(Player.P2));
        t.Verify();
    }

    [Fact]
    [Source("effects.asm:FlinchSideEffect")]
    public void Failed_flinch_clears_the_targets_recharge()
    {
        // Yellow only: pkmn and Red/Blue clear the recharge only when the flinch succeeds.
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, NoProc],
            [new("Gnawrat", "Overload Beam", "Flop")],
            [new("Bonehelm", "Head Bash")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Overload Beam"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 133;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MustRechargeEvent(P1(1)));
        log.Add(new MoveEvent(P2(1), Move("Head Bash"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 60;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.False(t.Active(Player.P1).Volatiles.Flinch);
        Assert.Equal([Choice.Move(1), Choice.Move(2)], t.Choices(Player.P1));
        t.Verify();
    }

    [Fact]
    [Source("effects.asm:FlinchSideEffect")]
    public void Flinch_move_against_a_Substitute_keeps_the_targets_recharge()
    {
        // The Substitute check comes before Yellow's recharge clear, so nothing is cleared.
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit],
            [new("Gnawrat", "Overload Beam", "Decoy")],
            [new("Bonehelm", "Head Bash", "Flop")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Decoy"), P1(1)));
        log.Add(new StartEvent(P1(1), StartReason.Substitute));
        t.ExpectedCreature(P1(1)).Hp -= 78;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        log.Add(new MoveEvent(P1(1), Move("Overload Beam"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 133;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MustRechargeEvent(P1(1)));
        log.Add(new MoveEvent(P2(1), Move("Head Bash"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Substitute));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal([Forced], t.Choices(Player.P1));
        t.Verify();
    }
}
