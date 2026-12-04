// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Poison, burn, freeze, paralysis, sleep, confusion and flinching.</summary>
public class StatusTests
{
    private static readonly Choice Forced = Choice.Move(0);

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Poison effect")]
    [Source("effects.asm:PoisonEffect")]
    [Source("core.asm:HandlePoisonBurnLeechSeed")]
    public void Poison_effect()
    {
        // (Badly) Poisons the target.
        {
            var t = new BattleTest(
                [Hit, Hit],
                [new("Voltfox", "Bad Venom", "Decoy"), new("Psyling", "Flop")],
                [new("Dustmoth", "Flop", "Bad Venom"), new("Dozetapir", "Venom Mist", "Flop")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Bad Venom"), P2(1)));
            log.Add(new ImmuneEvent(P2(1)));
            log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
            log.Add(new TurnEvent(2));
            // Poison-type creature cannot be poisoned
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            log.Add(new MoveEvent(P1(1), Move("Decoy"), P1(1)));
            log.Add(new StartEvent(P1(1), StartReason.Substitute));
            t.ExpectedCreature(P1(1)).Hp -= 83;
            log.Add(t.Damaged(P1(1)));
            log.Add(new MoveEvent(P2(1), Move("Bad Venom"), P1(1)));
            log.Add(new FailEvent(P1(1), FailReason.None));
            log.Add(new TurnEvent(3));
            // Substitute blocks poison
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
            Assert.Equal(0, t.ActualAt(P1(1)).Status);
            log.Add(t.Switched(P2(2)));
            log.Add(new MoveEvent(P1(1), Move("Bad Venom"), P2(2)));
            t.ExpectedCreature(P2(2)).Status = Status.Poison;
            log.Add(new StatusEvent(P2(2), t.ExpectedCreature(P2(2)).Status, StatusReason.None));
            log.Add(new TurnEvent(4));
            // Toxic damage increases each turn
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Switch(2)));
            Assert.Equal(t.ExpectedCreature(P2(2)).Status, t.ActualAt(P2(1)).Status);
            Assert.True(t.Active(Player.P2).Volatiles.Toxic);
            log.Add(t.Switched(P1(2)));
            log.Add(new MoveEvent(P2(2), Move("Venom Mist"), P1(2)));
            t.ExpectedCreature(P1(2)).Status = Status.Poison;
            log.Add(new StatusEvent(P1(2), t.ExpectedCreature(P1(2)).Status, StatusReason.None));
            t.ExpectedCreature(P2(2)).Hp -= 20;
            log.Add(t.Damaged(P2(2), DamageReason.Poison));
            log.Add(new TurnEvent(5));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Move(1)));
            Assert.Equal(t.ExpectedCreature(P1(2)).Status, t.ActualAt(P1(1)).Status);
            log.Add(new MoveEvent(P1(2), Move("Flop"), P1(2)));
            log.Add(new ActivateEvent(P1(2), ActivateReason.Splash));
            t.ExpectedCreature(P1(2)).Hp -= 15;
            log.Add(t.Damaged(P1(2), DamageReason.Poison));
            log.Add(new MoveEvent(P2(2), Move("Flop"), P2(2)));
            log.Add(new ActivateEvent(P2(2), ActivateReason.Splash));
            t.ExpectedCreature(P2(2)).Hp -= 40;
            log.Add(t.Damaged(P2(2), DamageReason.Poison));
            log.Add(new TurnEvent(6));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
            log.Add(new MoveEvent(P1(2), Move("Flop"), P1(2)));
            log.Add(new ActivateEvent(P1(2), ActivateReason.Splash));
            t.ExpectedCreature(P1(2)).Hp -= 15;
            log.Add(t.Damaged(P1(2), DamageReason.Poison));
            log.Add(new MoveEvent(P2(2), Move("Flop"), P2(2)));
            log.Add(new ActivateEvent(P2(2), ActivateReason.Splash));
            t.ExpectedCreature(P2(2)).Hp -= 60;
            log.Add(t.Damaged(P2(2), DamageReason.Poison));
            log.Add(new TurnEvent(7));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
            t.Verify();
        }
        {
            var t = new BattleTest(
                [Hit, Hit],
                [new("Moonbell", "Bad Venom", "Mend")],
                [new("Molepip", "Parasite Seed", "Mend") { Level = 14, StatExp = default }]);
            Assert.Equal(BattleResult.Default, t.Battle.Update(Choice.Pass, Choice.Pass));
            Assert.Equal(31, t.Active(Player.P2).Stats.Hp);
            Assert.Equal(BattleResult.Default, t.Battle.Update(Choice.Move(1), Choice.Move(1)));
            for (int i = 0; i < 29; i++)
            {
                Assert.Equal(BattleResult.Default, t.Battle.Update(Choice.Move(2), Choice.Move(2)));
            }
            Assert.Equal(30, t.Active(Player.P2).Volatiles.ToxicCounter);
            Assert.Equal(BattleResult.Win, t.Battle.Update(Choice.Move(2), Choice.Move(2)));
            t.Random.AssertExhausted();
        }
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: PoisonChance effect")]
    [Source("effects.asm:PoisonEffect")]
    public void PoisonChance_effect()
    {
        // Has a X% chance to poison the target.
        const byte LO_PROC = 51;
        const byte HI_PROC = 102;
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, HI_PROC, NoCrit, MaxDamage, Hit, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, LO_PROC, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit],
            [new("Stingjelly", "Venom Jab", "Ooze Bomb")],
            [new("Sleekcat", "Decoy", "Venom Jab", "Scratchy")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P2(1), Move("Venom Jab"), P1(1)));
        log.Add(new ResistedEvent(P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 5;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Venom Jab"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 18;
        log.Add(t.Damaged(P2(1)));
        log.Add(new TurnEvent(2));
        // Can't poison Poison-types / moves have different poison chances
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        // (255/256) ** 2 * (199/256) * (206/256) * (1/39) ** 2 * (204/256)
        Assert.Equal(0, t.ActualAt(P1(1)).Status);
        Assert.Equal(0, t.ActualAt(P2(1)).Status);
        log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Substitute));
        t.ExpectedCreature(P2(1)).Hp -= 83;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P1(1), Move("Ooze Bomb"), P2(1)));
        log.Add(new EndEvent(P2(1), EndReason.Substitute));
        log.Add(new TurnEvent(3));
        // Substitute prevents poison chance
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        // (255/256) * (206/256) * (1/39)
        Assert.Equal(0, t.ActualAt(P2(1)).Status);
        log.Add(new MoveEvent(P2(1), Move("Scratchy"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 46;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Venom Jab"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 18;
        log.Add(t.Damaged(P2(1)));
        t.ExpectedCreature(P2(1)).Status = Status.Poison;
        log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.None));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(3)));
        // (255/256) ** 2 * (199/256) * (206/256) * (1/39) ** 2 * (52/256)
        Assert.Equal(t.ExpectedCreature(P2(1)).Status, t.ActualAt(P2(1)).Status);
        log.Add(new MoveEvent(P2(1), Move("Scratchy"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 46;
        log.Add(t.Damaged(P1(1)));
        t.ExpectedCreature(P2(1)).Hp -= 20;
        log.Add(t.Damaged(P2(1), DamageReason.Poison));
        log.Add(new MoveEvent(P1(1), Move("Venom Jab"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 18;
        log.Add(t.Damaged(P2(1)));
        log.Add(new TurnEvent(5));
        // Can't poison already poisoned creature / poison causes residual damage
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(3)));
        // (255/256) ** 2 * (199/256) * (206/256) * (1/39) ** 2
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: BurnChance effect")]
    [Source("effects.asm:FreezeBurnParalyzeEffect")]
    [Source("core.asm:HalveAttackDueToBurn")]
    public void BurnChance_effect()
    {
        // Has a X% chance to burn the target.
        const byte LO_PROC = 25;
        const byte HI_PROC = 76;
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, HI_PROC, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, LO_PROC, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit],
            [new("Blazewing", "Cinder", "Blaze Blast")],
            [new("Bullhorn", "Decoy", "Blaze Blast", "Bump")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P2(1), Move("Blaze Blast"), P1(1)));
        log.Add(new ResistedEvent(P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 38;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Cinder"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 51;
        log.Add(t.Damaged(P2(1)));
        log.Add(new TurnEvent(2));
        // Can't burn Fire-types / moves have different burn chances
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        // (216/256) * (255/256) * (201/256) * (206/256) * (1/39) ** 2 * (230/256)
        Assert.Equal(0, t.ActualAt(P1(1)).Status);
        Assert.Equal(0, t.ActualAt(P2(1)).Status);
        log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Substitute));
        t.ExpectedCreature(P2(1)).Hp -= 88;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P1(1), Move("Blaze Blast"), P2(1)));
        log.Add(new EndEvent(P2(1), EndReason.Substitute));
        log.Add(new TurnEvent(3));
        // Substitute prevents burn chance
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        // (216/256) * (206/256) * (1/39)
        Assert.Equal(0, t.ActualAt(P2(1)).Status);
        log.Add(new MoveEvent(P2(1), Move("Bump"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 45;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Cinder"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 51;
        log.Add(t.Damaged(P2(1)));
        t.ExpectedCreature(P2(1)).Status = Status.Burn;
        log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.None));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(3)));
        // (242/256) * (255/256) * (201/256) * (206/256) * (1/39) ** 2 * (26/256)
        Assert.Equal(t.ExpectedCreature(P2(1)).Status, t.ActualAt(P2(1)).Status);
        log.Add(new MoveEvent(P2(1), Move("Bump"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 23;
        log.Add(t.Damaged(P1(1)));
        t.ExpectedCreature(P2(1)).Hp -= 22;
        log.Add(t.Damaged(P2(1), DamageReason.Burn));
        log.Add(new MoveEvent(P1(1), Move("Cinder"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 51;
        log.Add(t.Damaged(P2(1)));
        log.Add(new TurnEvent(5));
        // Can't burn already burnt creature / Burn lowers attack and causes residual damage
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(3)));
        // (242/256) * (255/256) * (201/256) * (206/256) * (1/39) ** 2
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: FreezeChance effect")]
    [Source("effects.asm:FreezeBurnParalyzeEffect")]
    [Source("effects.asm:CheckDefrost")]
    [Source("core.asm:CheckPlayerStatusConditions .FrozenCheck")]
    public void FreezeChance_effect()
    {
        // Has a 10% chance to freeze the target.
        const byte FRZ = 25;
        const byte PAR_CANT = 0;
        const byte MIN_WRAP = 0;
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, Hit, NoCrit, MinDamage, Hit, PAR_CANT, NoCrit, MinDamage, Hit, FRZ, NoCrit, MinDamage, Hit, FRZ, MIN_WRAP, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Miss, NoCrit, MinDamage, Miss, NoCrit, MinDamage, Hit],
            [new("Starfin", "Frost Ray"), new("Magmaw", "Frost Ray", "Flame Jet", "Decoy"), new("Lapjaw", "Body Slap")],
            [new("Frostdiva", "Static Pulse", "Snowstorm", "Flame Ring", "Flame Jet")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Frost Ray"), P2(1)));
        log.Add(new ResistedEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 35;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Static Pulse"), P1(1)));
        t.ExpectedCreature(P1(1)).Status = Status.Paralysis;
        log.Add(new StatusEvent(P1(1), t.ExpectedCreature(P1(1)).Status, StatusReason.None));
        log.Add(new TurnEvent(2));
        // Can't freeze Ice-types
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(t.ExpectedCreature(P1(1)).Status, t.ActualAt(P1(1)).Status);
        log.Add(new MoveEvent(P2(1), Move("Snowstorm"), P1(1)));
        log.Add(new ResistedEvent(P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 63;
        log.Add(t.Damaged(P1(1)));
        log.Add(new CantEvent(P1(1), CantReason.Paralysis));
        log.Add(new TurnEvent(3));
        // Can't freeze a creature which is already statused
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        log.Add(t.Switched(P1(2)));
        log.Add(new MoveEvent(P2(1), Move("Snowstorm"), P1(2)));
        t.ExpectedCreature(P1(2)).Hp -= 140;
        log.Add(t.Damaged(P1(2)));
        t.ExpectedCreature(P1(2)).Status = Status.Freeze;
        log.Add(new StatusEvent(P1(2), t.ExpectedCreature(P1(2)).Status, StatusReason.None));
        log.Add(new TurnEvent(4));
        // Can freeze Fire types
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Move(2)));
        Assert.Equal(t.ExpectedCreature(P1(2)).Status, t.ActualAt(P1(1)).Status);
        log.Add(new MoveEvent(P2(1), Move("Static Pulse"), P1(2)));
        log.Add(new FailEvent(P1(2), FailReason.None));
        log.Add(new CantEvent(P1(2), CantReason.Freeze));
        log.Add(new TurnEvent(5));
        // Freezing prevents action
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(1)));
        // ...Pokémon Showdown still lets you choose whatever
        Assert.Equal([Choice.Switch(2), Choice.Switch(3), Choice.Move(0)], t.Choices(Player.P1));
        log.Add(t.Switched(P1(3)));
        log.Add(new MoveEvent(P2(1), Move("Snowstorm"), P1(3)));
        t.ExpectedCreature(P1(3)).Hp -= 173;
        log.Add(t.Damaged(P1(3)));
        t.ExpectedCreature(P1(3)).Status = Status.Freeze;
        log.Add(new StatusEvent(P1(3), t.ExpectedCreature(P1(3)).Status, StatusReason.None));
        log.Add(new TurnEvent(6));
        // Freeze Clause Mod prevents multiple creature from being frozen
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(3), Choice.Move(2)));
        Assert.Equal(t.ExpectedCreature(P1(3)).Status, t.ActualAt(P1(1)).Status);
        log.Add(t.Switched(P1(2)));
        log.Add(new MoveEvent(P2(1), Move("Flame Ring"), P1(2)));
        log.Add(new ResistedEvent(P1(2)));
        t.ExpectedCreature(P1(2)).Hp -= 5;
        log.Add(t.Damaged(P1(2)));
        log.Add(new TurnEvent(7));
        // Fire Spin does not thaw frozen creature
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(3), Choice.Move(3)));
        Assert.Equal(t.ExpectedCreature(P1(2)).Status, t.ActualAt(P1(1)).Status);
        log.Add(new MoveEvent(P2(1), Move("Flame Ring"), P1(2)));
        t.ExpectedCreature(P1(2)).Hp -= 5;
        log.Add(t.Damaged(P1(2)));
        log.Add(new CantEvent(P1(2), CantReason.Freeze));
        log.Add(new TurnEvent(8));
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(0)));
        log.Add(new MoveEvent(P2(1), Move("Flame Jet"), P1(2)));
        log.Add(new ResistedEvent(P1(2)));
        t.ExpectedCreature(P1(2)).Hp -= 36;
        log.Add(t.Damaged(P1(2)));
        log.Add(new CureStatusEvent(P1(2), t.ExpectedCreature(P1(2)).Status, CureStatusReason.Message));
        t.ExpectedCreature(P1(2)).Status = 0;
        log.Add(new MoveEvent(P1(2), Move("Frost Ray"), P2(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P1(2)));
        log.Add(new TurnEvent(9));
        // Other Fire moves thaw frozen creature
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(4)));
        Assert.Equal(t.ExpectedCreature(P1(2)).Status, t.ActualAt(P1(1)).Status);
        log.Add(new MoveEvent(P2(1), Move("Snowstorm"), P1(2)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P2(1)));
        log.Add(new MoveEvent(P1(2), Move("Decoy"), P1(2)));
        log.Add(new StartEvent(P1(2), StartReason.Substitute));
        t.ExpectedCreature(P1(2)).Hp -= 83;
        log.Add(t.Damaged(P1(2)));
        log.Add(new TurnEvent(10));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(3), Choice.Move(2)));
        Assert.Equal(t.ExpectedCreature(P1(2)).Status, t.ActualAt(P1(1)).Status);
        log.Add(new MoveEvent(P2(1), Move("Snowstorm"), P1(2)));
        log.Add(new EndEvent(P1(2), EndReason.Substitute));
        log.Add(new MoveEvent(P1(2), Move("Decoy"), P1(2)));
        log.Add(new FailEvent(P1(2), FailReason.Weak));
        log.Add(new TurnEvent(11));
        // Substitute blocks Freeze
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(3), Choice.Move(2)));
        Assert.Equal(t.ExpectedCreature(P1(2)).Status, t.ActualAt(P1(1)).Status);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Paralyze effect")]
    [Source("move_effects/paralyze.asm:ParalyzeEffect_")]
    [Source("core.asm:CheckPlayerStatusConditions .ParalysisCheck")]
    public void Paralyze_effect()
    {
        // Paralyzes the target.
        const byte PROC = 62;
        const byte NO_PROC = 63;
        var t = new BattleTest(
            [Miss, Hit, NO_PROC, Hit, PROC, NO_PROC, Hit, NO_PROC, NO_PROC, Hit],
            [new("Coilfang", "Stare Down"), new("Tripledig", "Tremor", "Decoy")],
            [new("Magnetrio", "Static Pulse"), new("Shadowgas", "Bad Venom", "Static Pulse", "Stare Down")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Stare Down"), P2(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P1(1)));
        log.Add(new MoveEvent(P2(1), Move("Static Pulse"), P1(1)));
        log.Add(new StatusEvent(P1(1), Status.Paralysis, StatusReason.None));
        log.Add(new TurnEvent(2));
        // Glare can miss
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        log.Add(new MoveEvent(P2(1), Move("Static Pulse"), P1(1)));
        log.Add(new FailEvent(P1(1), FailReason.Paralysis));
        log.Add(new MoveEvent(P1(1), Move("Stare Down"), P2(1)));
        log.Add(new StatusEvent(P2(1), Status.Paralysis, StatusReason.None));
        log.Add(new TurnEvent(3));
        // Electric-type creature can be paralyzed
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        // (255/256) * (3/4) * (191/256) vs. (3/4) * (191/256)
        log.Add(t.Switched(P2(2)));
        log.Add(new CantEvent(P1(1), CantReason.Paralysis));
        log.Add(new TurnEvent(4));
        // Can be fully paralyzed
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Switch(2)));
        log.Add(new MoveEvent(P2(2), Move("Bad Venom"), P1(1)));
        log.Add(new FailEvent(P1(1), FailReason.None));
        log.Add(new MoveEvent(P1(1), Move("Stare Down"), P2(2)));
        log.Add(new StatusEvent(P2(2), Status.Paralysis, StatusReason.None));
        log.Add(new TurnEvent(5));
        // Glare ignores type immunity
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        // (216/256) * (3/4) * (191/256) vs. (3/4) * (191/256)
        log.Add(t.Switched(P1(2)));
        log.Add(new MoveEvent(P2(2), Move("Static Pulse"), P1(2)));
        log.Add(new ImmuneEvent(P1(2)));
        log.Add(new TurnEvent(6));
        // Thunder Wave does not ignore type immunity
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Move(2)));
        log.Add(new MoveEvent(P1(2), Move("Decoy"), P1(2)));
        log.Add(new StartEvent(P1(2), StartReason.Substitute));
        t.ExpectedCreature(P1(2)).Hp -= 68;
        log.Add(t.Damaged(P1(2)));
        log.Add(new MoveEvent(P2(2), Move("Stare Down"), P1(2)));
        log.Add(new StatusEvent(P1(2), Status.Paralysis, StatusReason.None));
        log.Add(new TurnEvent(7));
        // Primary paralysis ignores Substitute
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(3)));
        // Paralysis lowers speed
        Assert.Equal(Status.Paralysis, t.ActualAt(P2(1)).Status);
        Assert.Equal(79, t.Active(Player.P2).Stats.Speed);
        Assert.Equal(318, t.ActualAt(P2(1)).Stats.Speed);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: ParalyzeChance effect")]
    [Source("effects.asm:FreezeBurnParalyzeEffect")]
    public void ParalyzeChance_effect()
    {
        // Has a X% chance to paralyze the target.
        const byte HI_PROC = 76;
        const byte PAR_CAN = 255;
        const byte PAR_CANT = 0;
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, HI_PROC, NoCrit, MinDamage, Hit, HI_PROC, PAR_CAN, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, PAR_CANT, NoCrit, Hit],
            [new("Voltfox", "Belly Flop", "Zap"), new("Tripledig", "Tremor")],
            [new("Gnawrat", "Belly Flop", "Thunder Strike", "Decoy")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Belly Flop"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 64;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Thunder Strike"), P1(1)));
        log.Add(new ResistedEvent(P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 21;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(2));
        // Cannot paralyze a creature of the same type as the move
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        // (255/256) ** 2 * (191/256) * (208/256) * (1/39) ** 2
        Assert.Equal(0, t.ActualAt(P1(1)).Status);
        Assert.Equal(0, t.ActualAt(P2(1)).Status);
        log.Add(new MoveEvent(P1(1), Move("Zap"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 71;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Belly Flop"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 110;
        log.Add(t.Damaged(P1(1)));
        t.ExpectedCreature(P1(1)).Status = Status.Paralysis;
        log.Add(new StatusEvent(P1(1), t.ExpectedCreature(P1(1)).Status, StatusReason.None));
        log.Add(new TurnEvent(3));
        //  Moves have different paralysis rates / Electric-type creature can be paralyzed
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        // (255/256) ** 2 * (191/256) * (208/256) * (1/39) ** 2 * (230/256) * (77/256)
        Assert.Equal(t.ExpectedCreature(P1(1)).Status, t.ActualAt(P1(1)).Status);
        Assert.Equal(0, t.ActualAt(P2(1)).Status);
        log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Substitute));
        t.ExpectedCreature(P2(1)).Hp -= 78;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P1(1), Move("Zap"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Substitute));
        log.Add(new TurnEvent(4));
        // Paralysis lowers speed / Substitute block paralysis chance
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(3)));
        // (3/4) * (255/256) * (191/256) * (1/39)
        Assert.Equal(0, t.ActualAt(P2(1)).Status);
        log.Add(new MoveEvent(P2(1), Move("Belly Flop"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 110;
        log.Add(t.Damaged(P1(1)));
        log.Add(new CantEvent(P1(1), CantReason.Paralysis));
        log.Add(new TurnEvent(5));
        // Doesn't work if already statused / paralysis can prevent action
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        // (255/256) * (208/256) * (1/39) * (1/4)
        log.Add(t.Switched(P1(2)));
        log.Add(new MoveEvent(P2(1), Move("Thunder Strike"), P1(2)));
        log.Add(new ImmuneEvent(P1(2)));
        log.Add(new TurnEvent(6));
        // Doesn't trigger if the opponent is immune to the move
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Move(2)));
        t.Verify();
    }

    // No crit rolls for Spore (0 power). Sleep Clause is a Showdown rule, so the second creature
    // falls asleep as on the cartridge.
    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Sleep effect")]
    [Source("effects.asm:SleepEffect")]
    [Source("core.asm:CheckPlayerStatusConditions")]
    public void Sleep_effect()
    {
        var t = new BattleTest(
            [Hit, SleepTurns(1), Hit, SleepTurns(2), Hit, SleepTurns(2), NoCrit, MinDamage, Hit],
            [new("Sporecrab", "Doze Dust", "Slice")],
            [new("Pebblefist", "Bump"), new("Drowsyhog", "Water Shot")]);

        // Can wake up at once but still loses the turn.
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Doze Dust"), P2(1)));
        t.ExpectedLog.Add(new StatusEvent(P2(1), Status.Sleep(1), StatusReason.From, Move("Doze Dust")));
        t.ExpectedLog.Add(new CureStatusEvent(P2(1), Status.Sleep(1), CureStatusReason.Message));
        t.ExpectedLog.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(Status.None, t.ActualCreature(P2(1)).Status);

        // Can sleep for several turns.
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Doze Dust"), P2(1)));
        t.ExpectedLog.Add(new StatusEvent(P2(1), Status.Sleep(2), StatusReason.From, Move("Doze Dust")));
        t.ExpectedLog.Add(new CantEvent(P2(1), CantReason.Sleep));
        t.ExpectedLog.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        t.ExpectedCreature(P2(1)).Status = Status.Sleep(1);
        Assert.Equal(Status.Sleep(1), t.ActualCreature(P2(1)).Status);

        t.ExpectedLog.Add(t.Switched(P2(2)));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Doze Dust"), P2(2)));
        t.ExpectedCreature(P2(2)).Status = Status.Sleep(2);
        t.ExpectedLog.Add(new StatusEvent(P2(2), Status.Sleep(2), StatusReason.From, Move("Doze Dust")));
        t.ExpectedLog.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Switch(2)));

        // Can't sleep a sleeping creature (no hit roll); the counter only runs while in battle.
        t.ExpectedLog.Add(t.Switched(P2(1)));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Doze Dust"), P2(1)));
        t.ExpectedLog.Add(new FailEvent(P2(1), FailReason.Sleep));
        t.ExpectedLog.Add(new TurnEvent(5));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Switch(2)));
        Assert.Equal(Status.Sleep(1), t.ActualCreature(P2(1)).Status);

        // Eventually wakes up.
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Slice"), P2(1)));
        t.ExpectedLog.Add(new ResistedEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 17;
        t.ExpectedLog.Add(t.Damaged(P2(1)));
        t.ExpectedLog.Add(new CureStatusEvent(P2(1), Status.Sleep(1), CureStatusReason.Message));
        t.ExpectedLog.Add(new TurnEvent(6));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(0)));
        Assert.Equal(Status.None, t.ActualCreature(P2(1)).Status);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Confusion effect")]
    [Source("effects.asm:ConfusionEffect")]
    [Source("core.asm:CheckPlayerStatusConditions .IsConfused")]
    [Source("core.asm:HandleSelfConfusionDamage")]
    public void Confusion_effect()
    {
        // Causes the target to become confused.
        const byte CFZ_3 = 1;
        const byte CFZ_CAN = 0;
        const byte CFZ_CANT = 255;
        var t = new BattleTest(
            [Hit, Hit, CFZ_3, CFZ_CANT, Hit, CFZ_CAN, Hit, Hit],
            [new("Haunthand", "Dizzy Light", "Dark Shade")],
            [new("Shadowgas", "Decoy", "Quickstep")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Substitute));
        t.ExpectedCreature(P2(1)).Hp -= 80;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P1(1), Move("Dizzy Light"), P2(1)));
        log.Add(new FailEvent(P2(1), FailReason.None));
        log.Add(new TurnEvent(2));
        // Confusion is blocked by Substitute
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.False(t.Active(Player.P2).Volatiles.Confusion);
        log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
        log.Add(new FailEvent(P2(1), FailReason.Substitute));
        log.Add(new MoveEvent(P1(1), Move("Dark Shade"), P2(1)));
        log.Add(new EndEvent(P2(1), EndReason.Substitute));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        log.Add(new MoveEvent(P2(1), Move("Quickstep"), P2(1)));
        log.Add(new BoostEvent(P2(1), BoostReason.Speed, 2));
        log.Add(new MoveEvent(P1(1), Move("Dizzy Light"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Confusion));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        Assert.True(t.Active(Player.P2).Volatiles.Confusion);
        log.Add(new ActivateEvent(P2(1), ActivateReason.Confusion));
        // Confused creature can hurt themselves in confusion (typeless damage)
        t.ExpectedCreature(P2(1)).Hp -= 37;
        log.Add(t.Damaged(P2(1), DamageReason.Confusion));
        log.Add(new MoveEvent(P1(1), Move("Dizzy Light"), P2(1)));
        log.Add(new TurnEvent(5));
        // Can't confuse a creature that already has a confusion
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Confusion));
        log.Add(new MoveEvent(P2(1), Move("Quickstep"), P2(1)));
        log.Add(new BoostEvent(P2(1), BoostReason.Speed, 2));
        log.Add(new MoveEvent(P1(1), Move("Dark Shade"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 100;
        log.Add(t.Damaged(P2(1)));
        log.Add(new TurnEvent(6));
        // creature can still successfully move despite being confused
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        log.Add(new EndEvent(P2(1), EndReason.Confusion));
        log.Add(new MoveEvent(P2(1), Move("Quickstep"), P2(1)));
        log.Add(new BoostEvent(P2(1), BoostReason.Speed, 2));
        log.Add(new MoveEvent(P1(1), Move("Dark Shade"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 100;
        log.Add(t.Damaged(P2(1)));
        log.Add(new TurnEvent(7));
        // creature snap out of confusion
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        Assert.False(t.Active(Player.P2).Volatiles.Confusion);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: ConfusionChance effect")]
    public void ConfusionChance_effect()
    {
        // Has a 10% chance to confuse the target.
        const byte PROC = 24;
        const byte NO_PROC = 25;
        const byte CFZ_2 = 0;
        const byte CFZ_CAN = 0;
        var t = new BattleTest(
            [NoCrit, MaxDamage, Hit, PROC, CFZ_2, CFZ_CAN, NoCrit, MaxDamage, Hit, NoCrit, MaxDamage, Hit, NO_PROC],
            [new("Dustmoth", "Mind Ray", "Flop")],
            [new("Voltfox", "Decoy", "Quickstep")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Substitute));
        t.ExpectedCreature(P2(1)).Hp -= 83;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P1(1), Move("Mind Ray"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Substitute));
        log.Add(new StartEvent(P2(1), StartReason.Confusion));
        log.Add(new TurnEvent(2));
        // ConfusionChance works through substitute if it doesn't break
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.True(t.Active(Player.P2).Volatiles.Confusion);
        log.Add(new ActivateEvent(P2(1), ActivateReason.Confusion));
        log.Add(new MoveEvent(P2(1), Move("Quickstep"), P2(1)));
        log.Add(new BoostEvent(P2(1), BoostReason.Speed, 2));
        log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        log.Add(new EndEvent(P2(1), EndReason.Confusion));
        log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
        log.Add(new FailEvent(P2(1), FailReason.Substitute));
        log.Add(new MoveEvent(P1(1), Move("Mind Ray"), P2(1)));
        log.Add(new EndEvent(P2(1), EndReason.Substitute));
        log.Add(new TurnEvent(4));
        // Can't confuse after breaking the substitute
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.False(t.Active(Player.P2).Volatiles.Confusion);
        log.Add(new MoveEvent(P2(1), Move("Quickstep"), P2(1)));
        log.Add(new BoostEvent(P2(1), BoostReason.Speed, 2));
        log.Add(new MoveEvent(P1(1), Move("Mind Ray"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 49;
        log.Add(t.Damaged(P2(1)));
        log.Add(new TurnEvent(5));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        Assert.False(t.Active(Player.P2).Volatiles.Confusion);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: ConfusionChance effect")]
    [Source("effects.asm:ConfusionSideEffect")]
    public void ConfusionChance_without_a_Substitute()
    {
        var t = new BattleTest(
            [
                NoCrit, MaxDamage, Hit, ConfusionProc, ConfusionTurns(2),
                ConfusedCanMove,
                NoCrit, MaxDamage, Hit, ConfusionNoProc,
            ],
            [new("Dustmoth", "Mind Ray", "Flop")],
            [new("Voltfox", "Quickstep")]);

        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Quickstep"), P2(1)));
        t.ExpectedLog.Add(new BoostEvent(P2(1), BoostReason.Speed, 2));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Mind Ray"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 49;
        t.ExpectedLog.Add(t.Damaged(P2(1)));
        t.ExpectedLog.Add(new StartEvent(P2(1), StartReason.Confusion));
        t.ExpectedLog.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));

        t.ExpectedLog.Add(new ActivateEvent(P2(1), ActivateReason.Confusion));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Quickstep"), P2(1)));
        t.ExpectedLog.Add(new BoostEvent(P2(1), BoostReason.Speed, 2));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        t.ExpectedLog.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        t.ExpectedLog.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));

        // A third Agility fails: Speed is already at 999.
        t.ExpectedLog.Add(new EndEvent(P2(1), EndReason.Confusion));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Quickstep"), P2(1)));
        t.ExpectedLog.Add(new FailEvent(P2(1), FailReason.None));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Mind Ray"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 49;
        t.ExpectedLog.Add(t.Damaged(P2(1)));
        t.ExpectedLog.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.False(t.Battle.GetSide(Player.P2).Active.Volatiles.Confusion);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: FlinchChance effect")]
    [Source("effects.asm:FlinchSideEffect")]
    public void FlinchChance_effect()
    {
        // Has a X% chance to flinch the target.
        const byte LO_PROC = 25;
        const byte HI_PROC = 76;
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, HI_PROC, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, HI_PROC, NoCrit, MaxDamage, Hit, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, LO_PROC, NoCrit, MinDamage, Hit, LO_PROC, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, HI_PROC, NoCrit, MinDamage, Miss, NoCrit, MinDamage, Miss],
            [new("Gnawrat", "Big Fang", "Head Bash", "Overload Beam")],
            [new("Bonehelm", "Head Bash", "Overload Beam", "Decoy")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Big Fang"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 72;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Substitute));
        t.ExpectedCreature(P2(1)).Hp -= 80;
        log.Add(t.Damaged(P2(1)));
        log.Add(new TurnEvent(2));
        // Moves have different flinch rates
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(3)));
        log.Add(new MoveEvent(P1(1), Move("Head Bash"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Substitute));
        log.Add(new MoveEvent(P2(1), Move("Head Bash"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 60;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(3));
        // Substitute blocks flinch, flinch doesn't prevent movement when slower
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        // (255/256) ** 2 * (208/256) * (234/256) * (1/39) ** 2 * (77/256)
        log.Add(new MoveEvent(P1(1), Move("Head Bash"), P2(1)));
        log.Add(new EndEvent(P2(1), EndReason.Substitute));
        log.Add(new MoveEvent(P2(1), Move("Overload Beam"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 128;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MustRechargeEvent(P2(1)));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        // (255/256) * (229/256) * (208/256) * (234/256) * (1/39) ** 2
        log.Add(new MoveEvent(P1(1), Move("Big Fang"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 72;
        log.Add(t.Damaged(P2(1)));
        log.Add(new CantEvent(P2(1), CantReason.Flinch));
        log.Add(new TurnEvent(5));
        // Flinch prevents movement but counts as recharge turn
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Forced));
        log.Add(new MoveEvent(P1(1), Move("Big Fang"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 72;
        log.Add(t.Damaged(P2(1)));
        log.Add(new CantEvent(P2(1), CantReason.Flinch));
        log.Add(new TurnEvent(6));
        // Can prevent movement even without recharge
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        // (need to artificially recover HP to survive Gnawrat's Hyper Beam)
        t.ActualAt(P2(1)).Hp = 323;
        t.ExpectedCreature(P2(1)).Hp = 323;
        log.Add(new MoveEvent(P1(1), Move("Overload Beam"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 133;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MustRechargeEvent(P1(1)));
        log.Add(new MoveEvent(P2(1), Move("Head Bash"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 60;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(7));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(3), Choice.Move(1)));
        // (229/256) * (255/256) * (208/256) * (234/256) * (1/39) ** 2 (77/256)
        Assert.Equal([Choice.Move(1), Choice.Move(2), Choice.Move(3)], t.Choices(Player.P1));
        log.Add(new MoveEvent(P1(1), Move("Big Fang"), P2(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P1(1)));
        log.Add(new MoveEvent(P2(1), Move("Head Bash"), P1(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P2(1)));
        log.Add(new TurnEvent(8));
        // Flinch should clear recharge
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();
    }

    [Fact]
    [Source("core.asm:HandlePoisonBurnLeechSeed")]
    public void Leech_Seed_shares_and_raises_the_Toxic_counter()
    {
        var t = new BattleTest(
            [Hit],
            [new("Leafling", "Bad Venom") { Hp = 100 }],
            [new("Puffnurse", "Flop")]);

        // The foe is faster, so its first residual step comes before it is poisoned.
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        t.ExpectedLog.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Bad Venom"), P2(1)));
        t.ExpectedCreature(P2(1)).Status = Status.Poison;
        t.ExpectedLog.Add(new StatusEvent(P2(1), Status.Poison, StatusReason.None));
        t.ExpectedLog.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));

        t.Battle.GetSide(Player.P2).Active.Volatiles.LeechSeed = true;

        // 703 / 16 = 43: poison × 1, then Leech Seed × 2. The seeder gets the full 86 back.
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        t.ExpectedLog.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        t.ExpectedCreature(P2(1)).Hp -= 43;
        t.ExpectedLog.Add(t.Damaged(P2(1), DamageReason.Poison));
        t.ExpectedCreature(P2(1)).Hp -= 86;
        t.ExpectedLog.Add(t.Damaged(P2(1), DamageReason.LeechSeed));
        Creature seeder = t.ExpectedCreature(P1(1));
        seeder.Hp += 86;
        t.ExpectedLog.Add(new HealEvent(P1(1), seeder.Hp, seeder.Stats.Hp, seeder.Status, HealReason.Silent));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Bad Venom"), P2(1)));
        t.ExpectedLog.Add(new FailEvent(P2(1), FailReason.Poison));
        t.ExpectedLog.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(2, t.Battle.GetSide(Player.P2).Active.Volatiles.ToxicCounter);
        t.Verify();
    }
}
