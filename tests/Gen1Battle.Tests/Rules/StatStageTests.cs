// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Raising and lowering stats.</summary>
public class StatStageTests
{
    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: StatDown effect")]
    [Source("effects.asm:StatModifierDownEffect")]
    public void StatDown_effect()
    {
        var t = new BattleTest(
            [
                NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit,
                Hit, Hit,
                NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit,
                Hit,
            ],
            [new("Coilet", "Shriek", "Heave")],
            [new("Leafgrub", "Silk Spray", "Bump"), new("Wispgas", "Dark Shade")]);

        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Heave"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 75;
        t.ExpectedLog.Add(t.Damaged(P2(1)));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Bump"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 22;
        t.ExpectedLog.Add(t.Damaged(P1(1)));
        t.ExpectedLog.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));

        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Shriek"), P2(1)));
        t.ExpectedLog.Add(new BoostEvent(P2(1), BoostReason.Defense, -2));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Silk Spray"), P1(1)));
        t.ExpectedLog.Add(new BoostEvent(P1(1), BoostReason.Speed, -1));
        t.ExpectedLog.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(-1, t.Battle.GetSide(Player.P1).Active.Boosts.Speed);
        Assert.Equal(-2, t.Battle.GetSide(Player.P2).Active.Boosts.Defense);

        // The Speed drop changes the turn order; the Defense drop raises the damage.
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Bump"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 22;
        t.ExpectedLog.Add(t.Damaged(P1(1)));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Heave"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 149;
        t.ExpectedLog.Add(t.Damaged(P2(1)));
        t.ExpectedLog.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));

        // Type immunity doesn't matter.
        t.ExpectedLog.Add(t.Switched(P2(2)));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Shriek"), P2(2)));
        t.ExpectedLog.Add(new BoostEvent(P2(2), BoostReason.Defense, -2));
        t.ExpectedLog.Add(new TurnEvent(5));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Switch(2)));
        Assert.Equal(-2, t.Battle.GetSide(Player.P2).Active.Boosts.Defense);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: StatDownChance effect")]
    [Source("effects.asm:StatModifierDownEffect")]
    public void StatDownChance_effect()
    {
        var t = new BattleTest(
            [
                NoCrit, MinDamage, Hit, UnboostNoProc, NoCrit, MinDamage, Hit, UnboostProc,
                NoCrit, MinDamage, Hit, UnboostNoProc, NoCrit, MinDamage, Hit, UnboostProc,
                NoCrit, MinDamage, Hit, UnboostNoProc, NoCrit, MinDamage, Hit, UnboostNoProc,
            ],
            [new("Spoonmind", "Mind Crush")],
            [new("Starfin", "Foam Ray")]);

        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Mind Crush"), P2(1)));
        t.ExpectedLog.Add(new ResistedEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 60;
        t.ExpectedLog.Add(t.Damaged(P2(1)));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Foam Ray"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 57;
        t.ExpectedLog.Add(t.Damaged(P1(1)));
        t.ExpectedLog.Add(new BoostEvent(P1(1), BoostReason.Speed, -1));
        t.ExpectedLog.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(-1, t.Battle.GetSide(Player.P1).Active.Boosts.Speed);

        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Foam Ray"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 57;
        t.ExpectedLog.Add(t.Damaged(P1(1)));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Mind Crush"), P2(1)));
        t.ExpectedLog.Add(new ResistedEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 60;
        t.ExpectedLog.Add(t.Damaged(P2(1)));
        t.ExpectedLog.Add(new BoostEvent(P2(1), BoostReason.Special, -1));
        t.ExpectedLog.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(-1, t.Battle.GetSide(Player.P2).Active.Boosts.Special);

        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Foam Ray"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 39;
        t.ExpectedLog.Add(t.Damaged(P1(1)));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Mind Crush"), P2(1)));
        t.ExpectedLog.Add(new ResistedEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 91;
        t.ExpectedLog.Add(t.Damaged(P2(1)));
        t.ExpectedLog.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: StatUp effect")]
    [Source("effects.asm:StatModifierUpEffect")]
    public void StatUp_effect()
    {
        var t = new BattleTest(
            [
                NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit,
                NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit,
            ],
            [new("Scythewing", "Blade Dance", "Slice")],
            [new("Drowsyshell", "Tuck In", "Water Shot")]);

        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Slice"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 37;
        t.ExpectedLog.Add(t.Damaged(P2(1)));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Water Shot"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 54;
        t.ExpectedLog.Add(t.Damaged(P1(1)));
        t.ExpectedLog.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));

        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Blade Dance"), P1(1)));
        t.ExpectedLog.Add(new BoostEvent(P1(1), BoostReason.Attack, 2));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Tuck In"), P2(1)));
        t.ExpectedLog.Add(new BoostEvent(P2(1), BoostReason.Defense, 1));
        t.ExpectedLog.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(2, t.Battle.GetSide(Player.P1).Active.Boosts.Attack);
        Assert.Equal(1, t.Battle.GetSide(Player.P2).Active.Boosts.Defense);

        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Slice"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 49;
        t.ExpectedLog.Add(t.Damaged(P2(1)));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Water Shot"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 54;
        t.ExpectedLog.Add(t.Damaged(P1(1)));
        t.ExpectedLog.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        t.Verify();
    }

    // First block: raising your own stat re-applies the paralysis penalty to the foe's Speed.
    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Stat modification errors")]
    [Source("effects.asm:StatModifierUpEffect")]
    [Source("core.asm:QuarterSpeedDueToParalysis")]
    public void Raising_a_stat_reapplies_the_foes_paralysis()
    {
        var t = new BattleTest(
            [Hit, Hit, NotFullyParalyzed, Hit, NotFullyParalyzed, Hit],
            [new("Leafling", "Numb Dust", "Sprout Up") { Level = 6, StatExp = default }],
            [new("Finchlet", "Grit Throw") { Level = 56, StatExp = default }]);
        t.Start();

        Side p1 = t.Battle.GetSide(Player.P1);
        Side p2 = t.Battle.GetSide(Player.P2);
        Assert.Equal(12, p1.Active.Stats.Speed);
        Assert.Equal(84, p2.Active.Stats.Speed);

        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Grit Throw"), P1(1)));
        t.ExpectedLog.Add(new BoostEvent(P1(1), BoostReason.Accuracy, -1));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Numb Dust"), P2(1)));
        t.ExpectedLog.Add(new StatusEvent(P2(1), Status.Paralysis, StatusReason.None));
        t.ExpectedLog.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(12, p1.Active.Stats.Speed);
        Assert.Equal(21, p2.Active.Stats.Speed);

        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Grit Throw"), P1(1)));
        t.ExpectedLog.Add(new BoostEvent(P1(1), BoostReason.Accuracy, -1));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Sprout Up"), P1(1)));
        t.ExpectedLog.Add(new BoostEvent(P1(1), BoostReason.Special, 1));
        t.ExpectedLog.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        Assert.Equal(12, p1.Active.Stats.Speed);
        Assert.Equal(5, p2.Active.Stats.Speed);

        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Sprout Up"), P1(1)));
        t.ExpectedLog.Add(new BoostEvent(P1(1), BoostReason.Special, 1));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Grit Throw"), P1(1)));
        t.ExpectedLog.Add(new BoostEvent(P1(1), BoostReason.Accuracy, -1));
        t.ExpectedLog.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        Assert.Equal(12, p1.Active.Stats.Speed);
        Assert.Equal(1, p2.Active.Stats.Speed);
        t.Verify();
    }

    // Second block: a stat change on the paralysed creature itself (up or down) re-applies its own
    // penalty only when the foe lowers it; raising it re-applies the foe's (none here).
    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Stat modification errors")]
    [Source("effects.asm:StatModifierDownEffect")]
    [Source("core.asm:QuarterSpeedDueToParalysis")]
    public void Lowering_a_stat_reapplies_the_targets_own_paralysis()
    {
        var t = new BattleTest(
            [Hit, NotFullyParalyzed, Hit, FullyParalyzed, Hit, Hit, FullyParalyzed],
            [
                new("Leafling", "Numb Dust", "Sprout Up") { Level = 6, StatExp = default },
                new("Spikeshell", "Tuck In") { Level = 82, StatExp = default },
            ],
            [new("Squeakrat", "Static Pulse", "Tail Wag", "Silk Spray") { Level = 2, StatExp = default }]);
        t.Start();

        Side p1 = t.Battle.GetSide(Player.P1);
        Side p2 = t.Battle.GetSide(Player.P2);
        Assert.Equal(144, p1.Party[1].Stats.Speed);
        Assert.Equal(8, p2.Active.Stats.Speed);

        t.ExpectedLog.Add(t.Switched(P1(2)));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Static Pulse"), P1(2)));
        t.ExpectedLog.Add(new StatusEvent(P1(2), Status.Paralysis, StatusReason.None));
        t.ExpectedLog.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Move(1)));
        Assert.Equal(36, p1.Active.Stats.Speed);
        Assert.Equal(8, p2.Active.Stats.Speed);

        // Withdraw recalculates Defense only; Tail Whip quarters the paralysed Speed again.
        t.ExpectedLog.Add(new MoveEvent(P1(2), Move("Tuck In"), P1(2)));
        t.ExpectedLog.Add(new BoostEvent(P1(2), BoostReason.Defense, 1));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Tail Wag"), P1(2)));
        t.ExpectedLog.Add(new BoostEvent(P1(2), BoostReason.Defense, -1));
        t.ExpectedLog.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        Assert.Equal(9, p1.Active.Stats.Speed);
        Assert.Equal(8, p2.Active.Stats.Speed);

        t.ExpectedLog.Add(new CantEvent(P1(2), CantReason.Paralysis));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Tail Wag"), P1(2)));
        t.ExpectedLog.Add(new BoostEvent(P1(2), BoostReason.Defense, -1));
        t.ExpectedLog.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        Assert.Equal(2, p1.Active.Stats.Speed);
        Assert.Equal(8, p2.Active.Stats.Speed);

        // Lowering Speed itself recalculates it from the stage (144 × 2/3 = 96, quartered to 23).
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Silk Spray"), P1(2)));
        t.ExpectedLog.Add(new BoostEvent(P1(2), BoostReason.Speed, -1));
        t.ExpectedLog.Add(new CantEvent(P1(2), CantReason.Paralysis));
        t.ExpectedLog.Add(new TurnEvent(5));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(3)));
        Assert.Equal(23, p1.Active.Stats.Speed);
        Assert.Equal(8, p2.Active.Stats.Speed);
        t.Verify();
    }

    // Not a pkmn test: the 999 cap from StatModifierUpEffect.
    [Fact]
    [Source("effects.asm:StatModifierUpEffect")]
    public void Raising_a_stat_at_999_fails_but_still_gains_a_stage()
    {
        var t = new BattleTest(
            [],
            [new("Voltfox", "Quickstep")],
            [new("Shadowgas", "Flop")]);

        ActiveCreature active = t.Battle.GetSide(Player.P1).Active;
        for (int turn = 1; turn <= 4; turn++)
        {
            t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Quickstep"), P1(1)));
            t.ExpectedLog.Add(turn <= 2
                ? new BoostEvent(P1(1), BoostReason.Speed, 2)
                : new FailEvent(P1(1), FailReason.None));
            t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
            t.ExpectedLog.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
            t.ExpectedLog.Add(new TurnEvent((ushort)(turn + 1)));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        }

        // +2, +2 (capped at 999), then a failed +2 that keeps one stage, then a failed +1.
        Assert.Equal(999, active.Stats.Speed);
        Assert.Equal(5, active.Boosts.Speed);
        t.Verify();
    }
}
