// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Logging;
using Gen1Battle.Random;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Attacks with something extra: recoil, several hits, one-hit KOs, Counter...</summary>
public class AttackMoveTests
{
    private static readonly Choice Forced = Choice.Move(0);

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: OHKO effect")]
    [Source("core.asm:CalcHitChance")]
    [Source("move_effects/one_hit_ko.asm:OneHitKOEffect_")]
    public void OHKO_effect()
    {
        var t = new BattleTest(
            [NoCrit, MinDamage, Miss, NoCrit, MinDamage, NoCrit, MinDamage, Hit, NoCrit, Hit, NoCrit],
            [new("Clawcrab", "Pincer Snap"), new("Bullhorn", "Horn Spiral") { StatExp = default }],
            [new("Tripledig", "Rift"), new("Shadowgas", "Burrow")]);
        var log = t.ExpectedLog;

        // Misses with the hit roll; fails if the user is slower.
        log.Add(new MoveEvent(P2(1), Move("Rift"), P1(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P2(1)));
        log.Add(new MoveEvent(P1(1), Move("Pincer Snap"), P2(1)));
        log.Add(new ImmuneEvent(P2(1), ImmuneReason.OHKO));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));

        log.Add(new MoveEvent(P2(1), Move("Rift"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp = 0;
        log.Add(t.Damaged(P1(1)));
        log.Add(new OhkoEvent());
        log.Add(new FaintEvent(P1(1), true));
        Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Switch, ChoiceType.Pass), t.Update(Choice.Move(1), Choice.Move(1)));

        log.Add(t.Switched(P1(2)));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Pass));

        // Type immunity is logged as OHKO immunity when the user is slower.
        log.Add(t.Switched(P2(2)));
        log.Add(new MoveEvent(P1(2), Move("Horn Spiral"), P2(2)));
        log.Add(new ImmuneEvent(P2(2), ImmuneReason.OHKO));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Switch(2)));

        // An invulnerable target: no hit roll.
        log.Add(new MoveEvent(P2(2), Move("Burrow"), default));
        log.Add(new LastStillEvent());
        log.Add(new PrepareEvent(P2(2), Move("Burrow")));
        log.Add(new MoveEvent(P1(2), Move("Horn Spiral"), P2(2)));
        log.Add(new ImmuneEvent(P2(2), ImmuneReason.OHKO));
        log.Add(new TurnEvent(5));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();
    }

    /// <summary>Found by differential testing: pkmn cuts the product to 16 bits and treats the move as power 0.</summary>
    [Fact]
    [Source("core.asm:AdjustDamageForMoveType")]
    [Source("core.asm:HandleCounterMove")]
    public void OHKO_damage_is_resisted_at_full_precision_and_can_be_countered()
    {
        var random = new ScriptedRandom(NoCrit, MaxDamage, Hit);
        var battle = Battle.Create(
            BattleTest.Data, [new("Tripledig", "Blink", "Pincer Snap")], [new("Stonecoil", "Decoy")], random);
        battle.Update(Choice.Pass, Choice.Pass);
        battle.Update(Choice.Move(1), Choice.Move(1));

        // The Substitute takes the 65535 damage, halved by the Rock type.
        battle.Update(Choice.Move(2), Choice.Move(1));

        Assert.Equal(32767, battle.LastDamage);
        Assert.True(battle.GetSide(Player.P1).LastMove.Counterable);
        random.AssertExhausted();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: JumpKick effect")]
    [Source("core.asm:ApplyAttackToPlayerPokemon")]
    public void JumpKick_effect()
    {
        var t = new BattleTest(
            [NoCrit, MinDamage, Miss, Crit, MaxDamage, Hit, NoCrit, MinDamage, Miss, NoCrit, MinDamage, Miss],
            [new("Kickfist", "Hop Kick", "Decoy")],
            [new("Kickfist", "Leap Kick", "Decoy") { Level = 99 }]);
        var log = t.ExpectedLog;

        log.Add(new MoveEvent(P1(1), Move("Decoy"), P1(1)));
        log.Add(new StartEvent(P1(1), StartReason.Substitute));
        t.ExpectedCreature(P1(1)).Hp -= 75;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Substitute));
        t.ExpectedCreature(P2(1)).Hp -= 75;
        log.Add(t.Damaged(P2(1)));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));

        // With both Substitutes up, the crash damage hits the foe's Substitute.
        log.Add(new MoveEvent(P1(1), Move("Hop Kick"), P2(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P1(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Substitute));
        log.Add(new MoveEvent(P2(1), Move("Leap Kick"), P1(1)));
        log.Add(new CritEvent(P1(1)));
        log.Add(new EndEvent(P1(1), EndReason.Substitute));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));

        // 1 HP crash damage, unless only the user that crashed has a Substitute.
        log.Add(new MoveEvent(P1(1), Move("Hop Kick"), P2(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 1;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MoveEvent(P2(1), Move("Leap Kick"), P1(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P2(1)));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Recoil effect")]
    [Source("move_effects/recoil.asm:RecoilEffect_")]
    public void Recoil_effect()
    {
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, NoCrit, MaxDamage, Hit, NoCrit, MinDamage, Hit],
            [new("Drowsyhog", "Flop") { Hp = 1 }, new("Drillhorn", "Ram", "Flop")],
            [new("Bullhorn", "Reckless Ram", "Decoy")]);
        var log = t.ExpectedLog;

        // Recoil is at least 1 HP.
        log.Add(new MoveEvent(P2(1), Move("Reckless Ram"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 1;
        log.Add(t.Damaged(P1(1)));
        t.ExpectedCreature(P2(1)).Hp -= 1;
        log.Add(t.Damaged(P2(1), DamageReason.RecoilOf, P1(1)));
        log.Add(new FaintEvent(P1(1), true));
        Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Switch, ChoiceType.Pass), t.Update(Choice.Move(1), Choice.Move(1)));

        log.Add(t.Switched(P1(2)));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Pass));

        // No recoil when the move breaks a Substitute.
        log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Substitute));
        t.ExpectedCreature(P2(1)).Hp -= 88;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P1(2), Move("Ram"), P2(1)));
        log.Add(new EndEvent(P2(1), EndReason.Substitute));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));

        // A quarter of the damage dealt.
        log.Add(new MoveEvent(P2(1), Move("Reckless Ram"), P1(2)));
        log.Add(new ResistedEvent(P1(2)));
        t.ExpectedCreature(P1(2)).Hp -= 48;
        log.Add(t.Damaged(P1(2)));
        t.ExpectedCreature(P2(1)).Hp -= 12;
        log.Add(t.Damaged(P2(1), DamageReason.RecoilOf, P1(2)));
        log.Add(new MoveEvent(P1(2), Move("Flop"), P1(2)));
        log.Add(new ActivateEvent(P1(2), ActivateReason.Splash));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        t.Verify();
    }

    // The last pkmn roll (a crit roll for the 0-power stat move) is left out.
    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Struggle effect")]
    [Source("core.asm:AnyMoveToSelect")]
    [Source("move_effects/recoil.asm:RecoilEffect_")]
    public void Struggle_effect()
    {
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit],
            [new("Psyling", "Decoy", "Flop") { Hp = 64 }, new("Boulderhog", "Stiffen")],
            [new("Blazehound", "Flop") { PP = [1] }]);
        var log = t.ExpectedLog;

        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new MoveEvent(P1(1), Move("Decoy"), P1(1)));
        log.Add(new StartEvent(P1(1), StartReason.Substitute));
        t.ExpectedCreature(P1(1)).Hp -= 63;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));

        // Struggle is offered only once no move has PP.
        Assert.Equal(0, t.ActualCreature(P2(1)).Moves[0].PP);
        Assert.Equal([Choice.Move(0)], t.Choices(Player.P2));

        // No recoil when Struggle breaks a Substitute.
        log.Add(new MoveEvent(P2(1), Move("Strain"), P1(1)));
        log.Add(new EndEvent(P1(1), EndReason.Substitute));
        log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(0)));

        // Recoil is at least 1 HP.
        log.Add(new MoveEvent(P2(1), Move("Strain"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 1;
        log.Add(t.Damaged(P1(1)));
        t.ExpectedCreature(P2(1)).Hp -= 1;
        log.Add(t.Damaged(P2(1), DamageReason.RecoilOf, P1(1)));
        log.Add(new FaintEvent(P1(1), true));
        Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Switch, ChoiceType.Pass), t.Update(Choice.Move(2), Choice.Move(0)));

        log.Add(t.Switched(P1(2)));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Pass));

        // Type effectiveness applies; recoil is half the damage dealt.
        log.Add(new MoveEvent(P2(1), Move("Strain"), P1(2)));
        log.Add(new ResistedEvent(P1(2)));
        t.ExpectedCreature(P1(2)).Hp -= 16;
        log.Add(t.Damaged(P1(2)));
        t.ExpectedCreature(P2(1)).Hp -= 8;
        log.Add(t.Damaged(P2(1), DamageReason.RecoilOf, P1(2)));
        log.Add(new MoveEvent(P1(2), Move("Stiffen"), P1(2)));
        log.Add(new BoostEvent(P1(2), BoostReason.Defense, 1));
        log.Add(new TurnEvent(5));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(0)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: MultiHit effect")]
    public void MultiHit_effect()
    {
        // Hits two to five times. Has a 3/8 chance to hit two or three times, and a 1/8 chance to hit
        // four or five times. Damage is calculated once for the first hit and used for every hit. If
        // one of the hits breaks the target's substitute, the move ends.
        const byte hit3 = 1;
        const byte hit5 = 255;
        var t = new BattleTest(
            [NoCrit, MaxDamage, Hit, hit3, NoCrit, MaxDamage, Hit, hit5, hit5],
            [new("Pouchbeast", "Flurry Jab")],
            [new("Drowsyhog", "Decoy", "Flop")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Flurry Jab"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 31;
        log.Add(t.Damaged(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 31;
        log.Add(t.Damaged(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 31;
        log.Add(t.Damaged(P2(1)));
        log.Add(new HitCountEvent(P2(1), 3));
        log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Substitute));
        t.ExpectedCreature(P2(1)).Hp -= 95;
        log.Add(t.Damaged(P2(1)));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        log.Add(new MoveEvent(P1(1), Move("Flurry Jab"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Substitute));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Substitute));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Substitute));
        log.Add(new EndEvent(P2(1), EndReason.Substitute));
        log.Add(new HitCountEvent(P2(1), 4));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new TurnEvent(3));
        // Breaking a target's Substitute ends the move
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: DoubleHit effect")]
    public void DoubleHit_effect()
    {
        // Hits twice. Damage is calculated once for the first hit and used for both hits. If the first
        // hit breaks the target's substitute, the move ends.
        var t = new BattleTest(
            [NoCrit, MaxDamage, Hit, NoCrit, MaxDamage, Hit],
            [new("Bonehelm", "Bone Loop")],
            [new("Drowsyhog", "Decoy", "Flop") { Level = 80 }]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Bone Loop"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 91;
        log.Add(t.Damaged(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 91;
        log.Add(t.Damaged(P2(1)));
        log.Add(new HitCountEvent(P2(1), 2));
        log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Substitute));
        t.ExpectedCreature(P2(1)).Hp -= 77;
        log.Add(t.Damaged(P2(1)));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        log.Add(new MoveEvent(P1(1), Move("Bone Loop"), P2(1)));
        log.Add(new EndEvent(P2(1), EndReason.Substitute));
        log.Add(new HitCountEvent(P2(1), 1));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new TurnEvent(3));
        // Breaking a target's Substitute ends the move
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Twineedle effect")]
    public void Twineedle_effect()
    {
        // Hits twice, with the second hit having a 20% chance to poison the target. If the first hit
        // breaks the target's substitute, the move ends.
        const byte PROC = 51;
        const byte NO_PROC = 52;
        var t = new BattleTest(
            [Crit, MaxDamage, Hit, NoCrit, MinDamage, Hit, NO_PROC, NoCrit, MinDamage, Hit, PROC, NoCrit, MinDamage, Hit],
            [new("Stingdart", "Twin Sting")],
            [new("Orbling", "Decoy", "Flop"), new("Smogtwin", "Big Bang")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Substitute));
        t.ExpectedCreature(P2(1)).Hp -= 70;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P1(1), Move("Twin Sting"), P2(1)));
        log.Add(new CritEvent(P2(1)));
        log.Add(new EndEvent(P2(1), EndReason.Substitute));
        log.Add(new HitCountEvent(P2(1), 1));
        log.Add(new TurnEvent(2));
        // Breaking a target's Substitute ends the move
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new MoveEvent(P1(1), Move("Twin Sting"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 36;
        log.Add(t.Damaged(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 36;
        log.Add(t.Damaged(P2(1)));
        log.Add(new HitCountEvent(P2(1), 2));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        Assert.Equal(t.ExpectedCreature(P2(1)).Status, t.ActualCreature(P2(1)).Status);
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new MoveEvent(P1(1), Move("Twin Sting"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 36;
        log.Add(t.Damaged(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 36;
        log.Add(t.Damaged(P2(1)));
        t.ExpectedCreature(P2(1)).Status = Status.Poison;
        log.Add(new HitCountEvent(P2(1), 2));
        log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.None));
        log.Add(new TurnEvent(4));
        // The second hit can always poison the target
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        Assert.Equal(t.ExpectedCreature(P2(1)).Status, t.ActualCreature(P2(1)).Status);
        log.Add(t.Switched(P2(2)));
        log.Add(new MoveEvent(P1(1), Move("Twin Sting"), P2(2)));
        log.Add(new SuperEffectiveEvent(P2(2)));
        t.ExpectedCreature(P2(2)).Hp -= 45;
        log.Add(t.Damaged(P2(2)));
        t.ExpectedCreature(P2(2)).Hp -= 45;
        log.Add(t.Damaged(P2(2)));
        log.Add(new HitCountEvent(P2(2), 2));
        log.Add(new TurnEvent(5));
        // Poison types cannot be poisoned
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Switch(2)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Explode effect")]
    public void Explode_effect()
    {
        // The user faints after using this move, unless the target's substitute was broken by the
        // damage. The target's Defense is halved during damage calculation.
        var t = new BattleTest(
            [Hit, NoCrit, MaxDamage, Hit, NoCrit, MaxDamage, Hit, NoCrit, Hit],
            [new("Boomorb", "Big Bang", "Bad Venom") { Level = 80 }, new("Stonecoil", "Blow Up")],
            [new("Puffnurse", "Decoy", "Flop"), new("Shadowgas", "Dark Shade")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Bad Venom"), P2(1)));
        t.ExpectedCreature(P2(1)).Status = Status.Poison;
        log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.None));
        log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Substitute));
        t.ExpectedCreature(P2(1)).Hp -= 175;
        log.Add(t.Damaged(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 43;
        log.Add(t.Damaged(P2(1), DamageReason.Poison));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        log.Add(new MoveEvent(P1(1), Move("Big Bang"), P2(1)));
        log.Add(new EndEvent(P2(1), EndReason.Substitute));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        t.ExpectedCreature(P2(1)).Hp -= 86;
        log.Add(t.Damaged(P2(1), DamageReason.Poison));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        log.Add(new MoveEvent(P1(1), Move("Big Bang"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 342;
        log.Add(t.Damaged(P2(1)));
        t.ExpectedCreature(P1(1)).Hp = 0;
        log.Add(new FaintEvent(P1(1), true));
        Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Switch, ChoiceType.Pass), t.Update(Choice.Move(1), Choice.Move(2)));
        log.Add(t.Switched(P1(2)));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Pass));
        log.Add(t.Switched(P2(2)));
        log.Add(new MoveEvent(P1(2), Move("Blow Up"), P2(2)));
        log.Add(new ImmuneEvent(P2(2)));
        t.ExpectedCreature(P1(2)).Hp = 0;
        log.Add(new FaintEvent(P1(2), false));
        log.Add(new WinEvent(Player.P2));
        Assert.Equal(BattleResult.Lose, t.Update(Choice.Move(1), Choice.Switch(2)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Swift effect")]
    public void Swift_effect()
    {
        // This move does not check accuracy and hits even if the target is using Dig or Fly.
        var t = new BattleTest(
            [NoCrit, MinDamage],
            [new("Furkit", "Star Shot")],
            [new("Molepip", "Burrow")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P2(1), Move("Burrow"), default));
        log.Add(new LastStillEvent());
        log.Add(new PrepareEvent(P2(1), Move("Burrow")));
        log.Add(new MoveEvent(P1(1), Move("Star Shot"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 91;
        log.Add(t.Damaged(P2(1)));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: PayDay effect")]
    [Source("move_effects/pay_day.asm:PayDayEffect_")]
    public void PayDay_effect()
    {
        var t = new BattleTest(
            [NoCrit, MaxDamage, Hit, NoCrit, MaxDamage, Hit, Crit, MaxDamage, Hit],
            [new("Coincat", "Coin Toss")],
            [new("Drowsyhog", "Decoy", "Flop")]);
        var log = t.ExpectedLog;

        log.Add(new MoveEvent(P1(1), Move("Coin Toss"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 43;
        log.Add(t.Damaged(P2(1)));
        log.Add(new FieldActivateEvent());
        log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Substitute));
        t.ExpectedCreature(P2(1)).Hp -= 95;
        log.Add(t.Damaged(P2(1)));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));

        // Coins scatter when a Substitute takes the hit...
        log.Add(new MoveEvent(P1(1), Move("Coin Toss"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Substitute));
        log.Add(new FieldActivateEvent());
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));

        // ...but not when it breaks.
        log.Add(new MoveEvent(P1(1), Move("Coin Toss"), P2(1)));
        log.Add(new CritEvent(P2(1)));
        log.Add(new EndEvent(P2(1), EndReason.Substitute));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Counter effect")]
    public void Counter_effect()
    {
        // Deals damage to the opposing Pokemon equal to twice the damage dealt by the last move used in
        // the battle. This move ignores type immunity. Fails if the user moves first, or if the
        // opposing side's last move was Counter, had 0 power, or was not Normal or Fighting type. Fails
        // if the last move used by either side did 0 damage and was not Confuse Ray, Conversion, Focus
        // Energy, Glare, Haze, Leech Seed, Light Screen, Mimic, Mist, Poison Gas, Poison Powder,
        // Recover, Reflect, Rest, Soft-Boiled, Splash, Stun Spore, Substitute, Supersonic, Teleport,
        // Thunder Wave, Toxic, or Transform.
        const byte NO_PROC = 255;
        const byte MIN_HITS = 0;
        const byte SLP_3 = 3;
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, NO_PROC, NoCrit, NoCrit, MinDamage, Hit, MIN_HITS, NoCrit, Hit, NoCrit, NoCrit, Hit, NoCrit, Hit, NoCrit, MinDamage, Hit, MIN_HITS, NoCrit, Hit, NoCrit, Hit, NoCrit, Hit, NoCrit, Hit, NoCrit, Hit, Hit, SLP_3],
            [new("Orbling", "Thunder Strike", "Slap Slap", "Payback", "Sonic Ping"), new("Shadowgas", "Blink", "Body Toss"), new("Napbelly", "Lull Kiss", "Mirror Wall")],
            [new("Puffnurse", "Payback")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Thunder Strike"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 69;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Payback"), P1(1)));
        log.Add(new FailEvent(P2(1), FailReason.None));
        log.Add(new TurnEvent(2));
        // Fails for moves which are not Normal / Fighting
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        // (255/256) * (206/256) * (1/39) * (230/256)
        log.Add(new MoveEvent(P1(1), Move("Slap Slap"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 17;
        log.Add(t.Damaged(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 17;
        log.Add(t.Damaged(P2(1)));
        log.Add(new HitCountEvent(P2(1), 2));
        log.Add(new MoveEvent(P2(1), Move("Payback"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 34;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(3));
        // Deals back double damage to target, though only of the last hit of a multi-hit move
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        // (216/256) * (255/256) * (206/256) * (1/39) * (3/8)
        log.Add(new MoveEvent(P1(1), Move("Payback"), P2(1)));
        log.Add(new FailEvent(P1(1), FailReason.None));
        log.Add(new MoveEvent(P2(1), Move("Payback"), P1(1)));
        log.Add(new FailEvent(P2(1), FailReason.None));
        log.Add(new TurnEvent(4));
        // Cannot Counter an opponent's Counter
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(3), Choice.Move(1)));
        // (255/256) ** 2
        log.Add(new MoveEvent(P1(1), Move("Sonic Ping"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 20;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Payback"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 40;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(5));
        // Works on fixed damage moves including Sonic Boom
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(4), Choice.Move(1)));
        log.Add(new MoveEvent(P1(1), Move("Slap Slap"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 17;
        log.Add(t.Damaged(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 17;
        log.Add(t.Damaged(P2(1)));
        log.Add(new HitCountEvent(P2(1), 2));
        log.Add(new MoveEvent(P2(1), Move("Payback"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 34;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(6));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        // (216/256) * (255/256) * (206/256) * (1/39) * (3/8)
        log.Add(t.Switched(P1(2)));
        log.Add(new MoveEvent(P2(1), Move("Payback"), P1(2)));
        t.ExpectedCreature(P1(2)).Hp -= 68;
        log.Add(t.Damaged(P1(2)));
        log.Add(new TurnEvent(7));
        // Ignores type immunity and works across switches
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Move(1)));
        log.Add(new MoveEvent(P1(2), Move("Blink"), P1(2)));
        log.Add(new FailEvent(P1(2), FailReason.None));
        log.Add(new LastStillEvent());
        log.Add(new MoveEvent(P2(1), Move("Payback"), P1(2)));
        log.Add(new FailEvent(P2(1), FailReason.None));
        log.Add(new TurnEvent(8));
        // Certain zero damage moves like Teleport should not reset it
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        log.Add(new MoveEvent(P1(2), Move("Body Toss"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 100;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Payback"), P1(2)));
        t.ExpectedCreature(P1(2)).Hp -= 200;
        log.Add(t.Damaged(P1(2)));
        log.Add(new TurnEvent(9));
        // Fixed damage works with Seismic Toss
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        log.Add(t.Switched(P1(3)));
        log.Add(new MoveEvent(P2(1), Move("Payback"), P1(3)));
        t.ExpectedCreature(P1(3)).Hp -= 400;
        log.Add(t.Damaged(P1(3)));
        log.Add(new TurnEvent(10));
        // Last damage gets updated to the damage Counter inflicted and doubles again
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(3), Choice.Move(1)));
        log.Add(new MoveEvent(P1(3), Move("Lull Kiss"), P2(1)));
        t.ExpectedCreature(P2(1)).Status = Status.Sleep(3);
        log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.From, Move("Lull Kiss")));
        log.Add(new CantEvent(P2(1), CantReason.Sleep));
        log.Add(new TurnEvent(11));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        log.Add(new MoveEvent(P1(3), Move("Mirror Wall"), P1(3)));
        t.ExpectedCreature(P2(1)).Status -= 1;
        log.Add(new StartEvent(P1(3), StartReason.Reflect));
        log.Add(new CantEvent(P2(1), CantReason.Sleep));
        log.Add(new TurnEvent(12));
        // When slept, Counter's negative priority gets preserved
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Forced));
        t.Verify();
    }
}
