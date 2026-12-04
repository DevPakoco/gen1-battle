// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Damage, critical hits, accuracy and set-damage moves.</summary>
public class DamageTests
{
    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: accuracy (normal)")]
    [Source("core.asm:MoveHitTest")]
    public void Hit_if_roll_is_below_the_scaled_accuracy()
    {
        const byte hit = (85 * 255 / 100) - 1;
        const byte miss = hit + 1;
        var t = new BattleTest(
            [Crit, MaxDamage, hit, NoCrit, MinDamage, miss],
            [new("Jabfist", "Big Punch")],
            [new("Fourarm", "Big Punch")]);

        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Big Punch"), P2(1)));
        t.ExpectedLog.Add(new CritEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 159;
        t.ExpectedLog.Add(t.Damaged(P2(1)));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Big Punch"), P1(1)));
        t.ExpectedLog.Add(new LastMissEvent());
        t.ExpectedLog.Add(new MissEvent(P2(1)));
        t.ExpectedLog.Add(new TurnEvent(2));

        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: damage calc")]
    [Source("core.asm:CalculateDamage")]
    [Source("core.asm:AdjustDamageForMoveType")]
    [Source("core.asm:RandomizeDamage")]
    public void Damage_calc()
    {
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, Crit, MaxDamage, Hit, NoProc, NoCrit, Hit, NoCrit, MinDamage, Hit],
            [new("Starfin", "Water Shot", "Thunder Strike")],
            [new("Boulderhog", "Blaze Blast", "Heave")]);

        // STAB super effective non-critical min damage vs. non-STAB resisted critical max damage.
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Water Shot"), P2(1)));
        t.ExpectedLog.Add(new SuperEffectiveEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 248;
        t.ExpectedLog.Add(t.Damaged(P2(1)));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Blaze Blast"), P1(1)));
        t.ExpectedLog.Add(new CritEvent(P1(1)));
        t.ExpectedLog.Add(new ResistedEvent(P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 70;
        t.ExpectedLog.Add(t.Damaged(P1(1)));
        t.ExpectedLog.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));

        // Immune (crit roll and hit roll, no damage roll, no paralysis roll) vs. normal.
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Thunder Strike"), P2(1)));
        t.ExpectedLog.Add(new ImmuneEvent(P2(1)));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Heave"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 68;
        t.ExpectedLog.Add(t.Damaged(P1(1)));
        t.ExpectedLog.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        t.Verify();
    }

    // pkmn rolls a crit for String Shot; we do not (0-power move).
    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: type precedence")]
    [Source("core.asm:AdjustDamageForMoveType")]
    public void Type_chart_order_decides_rounding()
    {
        var t = new BattleTest(
            [Hit, NoCrit, MaxDamage, Hit],
            [new("Burrowpaw", "Venom Jab")],
            [new("Stingworm", "Silk Spray")]);

        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Silk Spray"), P1(1)));
        t.ExpectedLog.Add(new BoostEvent(P1(1), BoostReason.Speed, -1));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Venom Jab"), P2(1)));

        // Resisted by Poison first (earlier in the chart), then super effective against Bug: 20, not 21. No poison
        // roll: the target is a Poison type.
        t.ExpectedCreature(P2(1)).Hp -= 20;
        t.ExpectedLog.Add(t.Damaged(P2(1)));
        t.ExpectedLog.Add(new TurnEvent(2));

        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: HighCritical effect")]
    [Source("core.asm:CriticalHitTest")]
    public void High_critical_moves_quadruple_the_rate()
    {
        // 3 rotated left 3 bits is 24: below the high-crit rate 136, not below the normal rate 17.
        var t = new BattleTest(
            [3, MinDamage, Hit, 3, MinDamage, Hit],
            [new("Gripling", "Chop")],
            [new("Gripling", "Heave") { Level = 99 }]);

        t.ExpectedCreature(P1(1)).Hp -= 73;
        t.ExpectedCreature(P2(1)).Hp -= 92;
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Chop"), P2(1)));
        t.ExpectedLog.Add(new CritEvent(P2(1)));
        t.ExpectedLog.Add(t.Damaged(P2(1)));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Heave"), P1(1)));
        t.ExpectedLog.Add(t.Damaged(P1(1)));
        t.ExpectedLog.Add(new TurnEvent(2));

        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();
    }

    // pkmn rolls a crit for Growl; we do not (0-power move).
    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: 0 damage glitch")]
    [Source("core.asm:AdjustDamageForMoveType")]
    public void Zero_damage_after_type_adjustment_is_a_miss()
    {
        var t = new BattleTest(
            [Hit, NoCrit, Hit, Hit, Hit, NoCrit, Hit],
            [new("Leafling", "Snarl")],
            [
                new("Bellsprig", "Vine Lash") { Level = 2, StatExp = default },
                new("Puffnurse", "Vine Lash") { Level = 2, StatExp = default },
            ]);

        // STAB: 2 → 3, then halved twice: 1, 0. No damage roll (damage < 2), but still a hit roll.
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Snarl"), P2(1)));
        t.ExpectedLog.Add(new BoostEvent(P2(1), BoostReason.Attack, -1));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Vine Lash"), P1(1)));
        t.ExpectedLog.Add(new LastMissEvent());
        t.ExpectedLog.Add(new MissEvent(P2(1)));
        t.ExpectedLog.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));

        t.ExpectedLog.Add(t.Switched(P2(2)));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Snarl"), P2(2)));
        t.ExpectedLog.Add(new BoostEvent(P2(2), BoostReason.Attack, -1));
        t.ExpectedLog.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Switch(2)));

        // No STAB: 2 → 1 → 0.
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Snarl"), P2(2)));
        t.ExpectedLog.Add(new BoostEvent(P2(2), BoostReason.Attack, -1));
        t.ExpectedLog.Add(new MoveEvent(P2(2), Move("Vine Lash"), P1(1)));
        t.ExpectedLog.Add(new LastMissEvent());
        t.ExpectedLog.Add(new MissEvent(P2(2)));
        t.ExpectedLog.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: 1/256 miss glitch")]
    [Source("core.asm:MoveHitTest .doAccuracyCheck")]
    public void Full_accuracy_still_misses_on_255()
    {
        var t = new BattleTest(
            [Crit, MaxDamage, Miss, Crit, MaxDamage, Miss],
            [new("Balloonpuff", "Thump")],
            [new("Spinehare", "Scratchy")]);

        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Scratchy"), P1(1)));
        t.ExpectedLog.Add(new LastMissEvent());
        t.ExpectedLog.Add(new MissEvent(P2(1)));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Thump"), P2(1)));
        t.ExpectedLog.Add(new LastMissEvent());
        t.ExpectedLog.Add(new MissEvent(P1(1)));
        t.ExpectedLog.Add(new TurnEvent(2));

        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();
    }

    [Fact]
    [Source("core.asm:CriticalHitTest")]
    public void Zero_power_move_makes_no_crit_roll()
    {
        // pokeyellow's CriticalHitTest returns before BattleRandom when the move's power is 0.
        // pkmn rolls (and ignores) a crit here; we follow pokeyellow. A 0-power move with no
        // effect also skips the damage steps and the hit check, so it makes no roll at all.
        var t = new BattleTest([new("Sparkmouse", "Null Wave")], [new("Leafling", "Flop")]);

        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Null Wave"), P2(1)));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        t.ExpectedLog.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        t.ExpectedLog.Add(new TurnEvent(2));

        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: FixedDamage effect")]
    [Source("core.asm:ApplyAttackToEnemyPokemon")]
    public void Sonic_Boom_and_Dragon_Rage_ignore_types()
    {
        var t = new BattleTest(
            [Hit, Hit, Hit],
            [new("Orbling", "Sonic Ping")],
            [new("Wyrmling", "Wyrm Fury"), new("Wispgas", "Dark Shade")]);

        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Sonic Ping"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 20;
        t.ExpectedLog.Add(t.Damaged(P2(1)));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Wyrm Fury"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 40;
        t.ExpectedLog.Add(t.Damaged(P1(1)));
        t.ExpectedLog.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));

        // Hits a Ghost type with a Normal move.
        t.ExpectedLog.Add(t.Switched(P2(2)));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Sonic Ping"), P2(2)));
        t.ExpectedCreature(P2(2)).Hp -= 20;
        t.ExpectedLog.Add(t.Damaged(P2(2)));
        t.ExpectedLog.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Switch(2)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: LevelDamage effect")]
    [Source("core.asm:ApplyAttackToEnemyPokemon")]
    public void Seismic_Toss_and_Night_Shade_deal_the_level()
    {
        var t = new BattleTest(
            [Hit, Hit],
            [new("Wispgas", "Dark Shade") { Level = 22 }],
            [new("Moonpip", "Body Toss") { Level = 16 }]);

        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Dark Shade"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 22;
        t.ExpectedLog.Add(t.Damaged(P2(1)));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Body Toss"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 16;
        t.ExpectedLog.Add(t.Damaged(P1(1)));
        t.ExpectedLog.Add(new TurnEvent(2));

        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Psywave effect")]
    [Source("core.asm:ApplyAttackToEnemyPokemon")]
    public void Psywave_rerolls_until_below_the_cap_and_not_0()
    {
        // Level 59: cap 88, so 88 is re-rolled. Level 42: cap 63; 255 and 0 are re-rolled.
        var t = new BattleTest(
            [Hit, 88, 87, Hit, 255, 0, 0, 62],
            [new("Shadowgas", "Mind Wave") { Level = 59 }],
            [new("Moonbell", "Mind Wave") { Level = 42 }]);

        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Mind Wave"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 87;
        t.ExpectedLog.Add(t.Damaged(P2(1)));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Mind Wave"), P1(1)));
        t.ExpectedLog.Add(new FatalGlitchEvent(P2(1), FatalGlitch.PsywaveDesync));
        t.ExpectedCreature(P1(1)).Hp -= 62;
        t.ExpectedLog.Add(t.Damaged(P1(1)));
        t.ExpectedLog.Add(new TurnEvent(2));

        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();
    }

    // pkmn rolls a crit for Tail Whip; we do not (0-power move).
    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Psywave infinite loop")]
    [Source("core.asm:ApplyAttackToEnemyPokemon")]
    public void Psywave_at_level_1_deals_1_damage()
    {
        var t = new BattleTest(
            [Hit, Hit],
            [new("Emberpup", "Mind Wave") { Level = 1 }],
            [new("Squeakrat", "Tail Wag") { Level = 3 }]);

        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Tail Wag"), P1(1)));
        t.ExpectedLog.Add(new BoostEvent(P1(1), BoostReason.Defense, -1));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Mind Wave"), P2(1)));
        t.ExpectedLog.Add(new FatalGlitchEvent(P1(1), FatalGlitch.PsywaveFreeze));
        t.ExpectedCreature(P2(1)).Hp -= 1;
        t.ExpectedLog.Add(t.Damaged(P2(1)));
        t.ExpectedLog.Add(new TurnEvent(2));

        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: SuperFang effect")]
    [Source("core.asm:ApplyAttackToEnemyPokemon")]
    [Source("core.asm:MoveHitTest .dreamEaterCheck")]
    public void Super_Fang_halves_current_HP_and_Dream_Eater_needs_a_sleeping_target()
    {
        var t = new BattleTest(
            [Hit, Hit, NoCrit, MinDamage, Hit],
            [new("Gnawrat", "Fang Bite") { Hp = 1 }, new("Haunthand", "Dream Feast")],
            [new("Squeakrat", "Fang Bite")]);

        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Fang Bite"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 131;
        t.ExpectedLog.Add(t.Damaged(P2(1)));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Fang Bite"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 1;
        t.ExpectedLog.Add(t.Damaged(P1(1)));
        t.ExpectedLog.Add(new FaintEvent(P1(1), true));
        Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Switch, ChoiceType.Pass), t.Update(Choice.Move(1), Choice.Move(1)));

        t.ExpectedLog.Add(t.Switched(P1(2)));
        t.ExpectedLog.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Pass));

        // Dream Eater rolls crit and damage, then misses without a hit roll.
        t.ExpectedLog.Add(new MoveEvent(P1(2), Move("Dream Feast"), P2(1)));
        t.ExpectedLog.Add(new ImmuneEvent(P2(1)));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Fang Bite"), P1(2)));
        t.ExpectedCreature(P1(2)).Hp -= 146;
        t.ExpectedLog.Add(t.Damaged(P1(2)));
        t.ExpectedLog.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();
    }
}
