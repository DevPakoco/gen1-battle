// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Moves that restore HP.</summary>
public class HealingMoveTests
{
    private static readonly Choice Forced = Choice.Move(0);

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Heal effect")]
    [Source("move_effects/heal.asm:HealEffect_")]
    public void Heal_effect()
    {
        var t = new BattleTest(
            [Crit, MaxDamage, Hit, NoCrit, MinDamage, Hit],
            [new("Spoonmind", "Mend", "Big Kick")],
            [new("Puffnurse", "Egg Mend", "Big Punch") { Hp = 448 }]);
        var log = t.ExpectedLog;

        // Fails at full HP, or when max HP − HP is 255 or 511 (HP recovery move failure glitch).
        log.Add(new MoveEvent(P1(1), Move("Mend"), P1(1)));
        log.Add(new FailEvent(P1(1), FailReason.None));
        log.Add(new MoveEvent(P2(1), Move("Egg Mend"), P2(1)));
        log.Add(new FailEvent(P2(1), FailReason.None));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));

        log.Add(new MoveEvent(P1(1), Move("Big Kick"), P2(1)));
        log.Add(new CritEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 362;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Big Punch"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 51;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));

        // Heals half of max HP.
        log.Add(new MoveEvent(P1(1), Move("Mend"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp += 51;
        log.Add(t.Healed(P1(1)));
        log.Add(new MoveEvent(P2(1), Move("Egg Mend"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp += 351;
        log.Add(t.Healed(P2(1)));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();
    }

    // Rest sleeps for 2 turns; pkmn also sets a "self-inflicted" bit that the cartridge does not have.
    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Rest effect")]
    [Source("move_effects/heal.asm:HealEffect_")]
    public void Rest_effect()
    {
        var t = new BattleTest(
            [Hit, NoCrit, MinDamage, Hit, NotFullyParalyzed, NoCrit, MinDamage, Hit],
            [new("Polypixel", "Static Pulse", "Bump", "Nap"), new("Serpentide", "Body Slap")],
            [new("Puffnurse", "Nap", "Flop") { Hp = 192 }, new("Frostdiva", "Swirl Eyes")]);
        var log = t.ExpectedLog;

        // Fails when max HP − HP is 255 or 511.
        log.Add(new MoveEvent(P2(1), Move("Nap"), P2(1)));
        log.Add(new FailEvent(P2(1), FailReason.None));
        log.Add(new MoveEvent(P1(1), Move("Static Pulse"), P2(1)));
        t.ExpectedCreature(P2(1)).Status = Status.Paralysis;
        log.Add(new StatusEvent(P2(1), Status.Paralysis, StatusReason.None));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(49, t.Active(Player.P2).Stats.Speed);
        Assert.Equal(198, t.ActualCreature(P2(1)).Stats.Speed);

        log.Add(new MoveEvent(P1(1), Move("Bump"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 77;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Nap"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp += 588;
        t.ExpectedCreature(P2(1)).Status = Status.Sleep(2);
        log.Add(new StatusEvent(P2(1), Status.Sleep(2), StatusReason.From, Move("Nap")));
        log.Add(t.Healed(P2(1), HealReason.Silent));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        Assert.Equal(Status.Sleep(2), t.ActualCreature(P2(1)).Status);
        Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(2), Choice.Move(3)], t.Choices(Player.P1));
        Assert.Equal([Choice.Switch(2), Choice.Move(0)], t.Choices(Player.P2));

        log.Add(new MoveEvent(P1(1), Move("Bump"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 77;
        log.Add(t.Damaged(P2(1)));
        t.ExpectedCreature(P2(1)).Status--;
        log.Add(new CantEvent(P2(1), CantReason.Sleep));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Forced));

        // Fails at full HP. Waking takes the turn; the paralysis Speed penalty stays.
        log.Add(new MoveEvent(P1(1), Move("Nap"), P1(1)));
        log.Add(new FailEvent(P1(1), FailReason.None));
        log.Add(new CureStatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, CureStatusReason.Message));
        t.ExpectedCreature(P2(1)).Status = Status.None;
        log.Add(new TurnEvent(5));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(3), Forced));
        Assert.Equal(Status.None, t.ActualCreature(P2(1)).Status);
        Assert.Equal(49, t.Active(Player.P2).Stats.Speed);
        Assert.Equal(198, t.ActualCreature(P2(1)).Stats.Speed);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: DrainHP effect")]
    [Source("move_effects/drain_hp.asm:DrainHPEffect_")]
    public void DrainHP_effect()
    {
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit],
            [new("Drowsyhog", "Flop") { Hp = 1 }, new("Dustwing", "Deep Sip")],
            [new("Sporecrab", "Sap Bite") { Hp = 300 }]);
        var log = t.ExpectedLog;

        // Heals at least 1 HP.
        log.Add(new MoveEvent(P2(1), Move("Sap Bite"), P1(1)));
        log.Add(new SuperEffectiveEvent(P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 1;
        log.Add(t.Damaged(P1(1)));
        t.ExpectedCreature(P2(1)).Hp += 1;
        log.Add(t.Healed(P2(1), HealReason.Drain, P1(1)));
        log.Add(new FaintEvent(P1(1), true));
        Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Switch, ChoiceType.Pass), t.Update(Choice.Move(1), Choice.Move(1)));

        log.Add(t.Switched(P1(2)));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Pass));

        // Heals half the damage dealt, unless already at full HP.
        log.Add(new MoveEvent(P1(2), Move("Deep Sip"), P2(1)));
        log.Add(new ResistedEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 6;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Sap Bite"), P1(2)));
        log.Add(new ResistedEvent(P1(2)));
        t.ExpectedCreature(P1(2)).Hp -= 16;
        log.Add(t.Damaged(P1(2)));
        t.ExpectedCreature(P2(1)).Hp += 8;
        log.Add(t.Healed(P2(1), HealReason.Drain, P1(2)));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();
    }

    // No crit roll for the sleep move on turn 2.
    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: DreamEater effect")]
    [Source("core.asm:MoveHitTest")]
    [Source("move_effects/drain_hp.asm:DrainHPEffect_")]
    public void DreamEater_effect()
    {
        var t = new BattleTest(
            [
                NoCrit, MinDamage, Hit, 255, NoCrit, MinDamage, Hit,
                NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit,
            ],
            [new("Pendulum", "Dream Feast", "Swirl Eyes", "Flop") { Hp = 100 }],
            [new("Balloonfluff", "Flop") { Hp = 182 }, new("Shadowgas", "Decoy", "Nap")]);
        var log = t.ExpectedLog;

        // Fails unless the target is asleep (no hit roll).
        log.Add(new MoveEvent(P1(1), Move("Dream Feast"), P2(1)));
        log.Add(new ImmuneEvent(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));

        log.Add(new MoveEvent(P1(1), Move("Swirl Eyes"), P2(1)));
        log.Add(new StatusEvent(P2(1), Status.Sleep(7), StatusReason.From, Move("Swirl Eyes")));
        t.ExpectedCreature(P2(1)).Status = Status.Sleep(6);
        log.Add(new CantEvent(P2(1), CantReason.Sleep));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));

        // Heals half the damage dealt.
        log.Add(new MoveEvent(P1(1), Move("Dream Feast"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 181;
        log.Add(t.Damaged(P2(1)));
        t.ExpectedCreature(P1(1)).Hp += 90;
        log.Add(t.Healed(P1(1), HealReason.Drain, P2(1)));
        t.ExpectedCreature(P2(1)).Status = Status.Sleep(5);
        log.Add(new CantEvent(P2(1), CantReason.Sleep));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Forced));

        // Heals at least 1 HP.
        log.Add(new MoveEvent(P1(1), Move("Dream Feast"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 1;
        log.Add(t.Damaged(P2(1)));
        t.ExpectedCreature(P1(1)).Hp += 1;
        log.Add(t.Healed(P1(1), HealReason.Drain, P2(1)));
        log.Add(new FaintEvent(P2(1), true));
        Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Pass, ChoiceType.Switch), t.Update(Choice.Move(1), Forced));

        log.Add(t.Switched(P2(2)));
        log.Add(new TurnEvent(5));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Pass, Choice.Switch(2)));

        log.Add(new MoveEvent(P2(2), Move("Decoy"), P2(2)));
        log.Add(new StartEvent(P2(2), StartReason.Substitute));
        t.ExpectedCreature(P2(2)).Hp -= 80;
        log.Add(t.Damaged(P2(2)));
        log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        log.Add(new TurnEvent(6));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(3), Choice.Move(1)));
        Assert.Equal(81, t.Active(Player.P2).Volatiles.SubstituteHp);

        // Breaking a Substitute heals nothing.
        log.Add(new MoveEvent(P2(2), Move("Nap"), P2(2)));
        t.ExpectedCreature(P2(2)).Hp += 80;
        t.ExpectedCreature(P2(2)).Status = Status.Sleep(2);
        log.Add(new StatusEvent(P2(2), Status.Sleep(2), StatusReason.From, Move("Nap")));
        log.Add(t.Healed(P2(2), HealReason.Silent));
        log.Add(new MoveEvent(P1(1), Move("Dream Feast"), P2(2)));
        log.Add(new SuperEffectiveEvent(P2(2)));
        log.Add(new EndEvent(P2(2), EndReason.Substitute));
        log.Add(new TurnEvent(7));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        Assert.Equal(0, t.Active(Player.P2).Volatiles.SubstituteHp);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: DreamEater effect")]
    [Source("core.asm:MoveHitTest")]
    public void DreamEater_vs_invulnerable()
    {
        var t = new BattleTest([NoCrit, MinDamage], [new("Dozetapir", "Dream Feast")], [new("Tripledig", "Burrow")]);
        var log = t.ExpectedLog;

        // The Dream Eater check comes before the invulnerability check.
        log.Add(new MoveEvent(P2(1), Move("Burrow"), default));
        log.Add(new LastStillEvent());
        log.Add(new PrepareEvent(P2(1), Move("Burrow")));
        log.Add(new MoveEvent(P1(1), Move("Dream Feast"), P2(1)));
        log.Add(new ImmuneEvent(P2(1)));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: LeechSeed effect")]
    public void LeechSeed_effect()
    {
        // At the end of each of the target's turns, The Pokemon at the user's position steals 1/16 of
        // the target's maximum HP, rounded down and multiplied by the target's current Toxic counter if
        // it has one, even if the target currently has less than that amount of HP remaining. If the
        // target switches out or any Pokemon uses Haze, this effect ends. Grass-type Pokemon are immune
        // to this move.
        var t = new BattleTest(
            [Hit, Miss, Hit, Hit, Hit, Hit],
            [new("Bloomback", "Parasite Seed"), new("Palmhead", "Parasite Seed", "Flop")],
            [new("Shadowgas", "Parasite Seed", "Decoy", "Dark Shade"), new("Drowsyshell", "Flop") { Hp = 1 }]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P2(1), Move("Parasite Seed"), P1(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P2(1)));
        log.Add(new MoveEvent(P1(1), Move("Parasite Seed"), P2(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P1(1)));
        log.Add(new TurnEvent(2));
        // Leed Seed can miss / Grass-type Pokémon are immune
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        // (229/256) * (27/256)
        log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Substitute));
        t.ExpectedCreature(P2(1)).Hp -= 80;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P1(1), Move("Parasite Seed"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.LeechSeed));
        log.Add(new TurnEvent(3));
        // Leech Seed ignores Substitute
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        log.Add(t.Switched(P1(2)));
        log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
        log.Add(new FailEvent(P2(1), FailReason.Substitute));
        t.ExpectedCreature(P2(1)).Hp -= 20;
        log.Add(t.Damaged(P2(1), DamageReason.LeechSeed));
        log.Add(new TurnEvent(4));
        // Leech Seed does not |-heal| when at full health
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Move(2)));
        log.Add(new MoveEvent(P2(1), Move("Dark Shade"), P1(2)));
        t.ExpectedCreature(P1(2)).Hp -= 100;
        log.Add(t.Damaged(P1(2)));
        t.ExpectedCreature(P2(1)).Hp -= 20;
        log.Add(t.Damaged(P2(1), DamageReason.LeechSeed));
        t.ExpectedCreature(P1(2)).Hp += 20;
        log.Add(t.Healed(P1(2), HealReason.Silent));
        log.Add(new MoveEvent(P1(2), Move("Parasite Seed"), P2(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P1(2)));
        log.Add(new TurnEvent(5));
        // Leech Seed fails if already seeded / heals back damage
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(3)));
        log.Add(t.Switched(P2(2)));
        log.Add(new MoveEvent(P1(2), Move("Parasite Seed"), P2(2)));
        log.Add(new StartEvent(P2(2), StartReason.LeechSeed));
        log.Add(new TurnEvent(6));
        // Switching breaks Leech Seed
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Switch(2)));
        log.Add(new MoveEvent(P1(2), Move("Flop"), P1(2)));
        log.Add(new ActivateEvent(P1(2), ActivateReason.Splash));
        log.Add(new MoveEvent(P2(2), Move("Flop"), P2(2)));
        log.Add(new ActivateEvent(P2(2), ActivateReason.Splash));
        t.ExpectedCreature(P2(2)).Hp = 0;
        log.Add(t.Damaged(P2(2), DamageReason.LeechSeed));
        t.ExpectedCreature(P1(2)).Hp += 24;
        log.Add(t.Healed(P1(2), HealReason.Silent));
        log.Add(new FaintEvent(P2(2), true));
        // Leech Seed's uncapped damage is added back
        Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Pass, ChoiceType.Switch), t.Update(Choice.Move(2), Choice.Move(1)));
        t.Verify();
    }
}
