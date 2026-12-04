// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Cartridge glitches with stats and damage.</summary>
public class StatGlitchTests
{
    private static readonly Choice Forced = Choice.Move(0);

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Min/max stat recalculation bug")]
    public void Min_max_stat_recalculation_bug()
    {
        const byte PAR_CAN = 255;
        const byte HI_PROC = 76;
        var t = new BattleTest(
            [Hit, Hit, PAR_CAN, Hit, Hit, Hit, NoCrit, MinDamage, Hit, HI_PROC, PAR_CAN, Hit, PAR_CAN, Hit, PAR_CAN],
            [new("Voltfox", "Silk Spray", "Static Pulse", "Slurp", "Flop")],
            [new("Spiralshell", "Flop", "Nap") { Level = 51, Hp = 1 }]);
        var log = t.ExpectedLog;
        t.Start();
        Assert.Equal(88, t.Active(Player.P2).Stats.Speed);
        log.Add(new MoveEvent(P1(1), Move("Silk Spray"), P2(1)));
        log.Add(new BoostEvent(P2(1), BoostReason.Speed, -1));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(-1, t.Active(Player.P2).Boosts.Speed);
        Assert.Equal(58, t.Active(Player.P2).Stats.Speed);
        log.Add(new MoveEvent(P1(1), Move("Static Pulse"), P2(1)));
        t.ExpectedCreature(P2(1)).Status = Status.Paralysis;
        log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.None));
        log.Add(new MoveEvent(P2(1), Move("Nap"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp += 143;
        t.ExpectedCreature(P2(1)).Status = Status.Sleep(2);
        log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.From, Move("Nap")));
        log.Add(t.Healed(P2(1), HealReason.Silent));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        Assert.Equal(-1, t.Active(Player.P2).Boosts.Speed);
        Assert.Equal(14, t.Active(Player.P2).Stats.Speed);
        log.Add(new MoveEvent(P1(1), Move("Silk Spray"), P2(1)));
        log.Add(new BoostEvent(P2(1), BoostReason.Speed, -1));
        log.Add(new CantEvent(P2(1), CantReason.Sleep));
        t.ExpectedCreature(P2(1)).Status -= 1;
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Forced));
        Assert.Equal(-2, t.Active(Player.P2).Boosts.Speed);
        Assert.Equal(44, t.Active(Player.P2).Stats.Speed);
        log.Add(new MoveEvent(P1(1), Move("Silk Spray"), P2(1)));
        log.Add(new BoostEvent(P2(1), BoostReason.Speed, -1));
        log.Add(new CureStatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, CureStatusReason.Message));
        t.ExpectedCreature(P2(1)).Status = 0;
        log.Add(new TurnEvent(5));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Forced));
        Assert.Equal(-3, t.Active(Player.P2).Boosts.Speed);
        Assert.Equal(35, t.Active(Player.P2).Stats.Speed);
        log.Add(new MoveEvent(P1(1), Move("Silk Spray"), P2(1)));
        log.Add(new BoostEvent(P2(1), BoostReason.Speed, -1));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new TurnEvent(6));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(-4, t.Active(Player.P2).Boosts.Speed);
        Assert.Equal(29, t.Active(Player.P2).Stats.Speed);
        log.Add(new MoveEvent(P1(1), Move("Slurp"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 22;
        log.Add(t.Damaged(P2(1)));
        t.ExpectedCreature(P2(1)).Status = Status.Paralysis;
        log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.None));
        log.Add(new MoveEvent(P2(1), Move("Nap"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp += 22;
        t.ExpectedCreature(P2(1)).Status = Status.Sleep(2);
        log.Add(new StatusEvent(P2(1), Status.Sleep(2), StatusReason.From, Move("Nap")));
        log.Add(t.Healed(P2(1), HealReason.Silent));
        log.Add(new TurnEvent(7));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(3), Choice.Move(2)));
        // (255/256) * (191/256) * (1/39) * (77/256) * (3/4)
        Assert.Equal(-4, t.Active(Player.P2).Boosts.Speed);
        Assert.Equal(7, t.Active(Player.P2).Stats.Speed);
        log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        log.Add(new CantEvent(P2(1), CantReason.Sleep));
        t.ExpectedCreature(P2(1)).Status -= 1;
        log.Add(new TurnEvent(8));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(4), Forced));
        log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        log.Add(new CureStatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, CureStatusReason.Message));
        t.ExpectedCreature(P2(1)).Status = 0;
        log.Add(new TurnEvent(9));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(4), Forced));
        log.Add(new MoveEvent(P1(1), Move("Static Pulse"), P2(1)));
        t.ExpectedCreature(P2(1)).Status = Status.Paralysis;
        log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.None));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new TurnEvent(10));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        Assert.Equal(-4, t.Active(Player.P2).Boosts.Speed);
        Assert.Equal(1, t.Active(Player.P2).Stats.Speed);
        log.Add(new MoveEvent(P1(1), Move("Silk Spray"), P2(1)));
        log.Add(new FailEvent(P2(1), FailReason.None));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new TurnEvent(11));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(-4, t.Active(Player.P2).Boosts.Speed);
        Assert.Equal(1, t.Active(Player.P2).Stats.Speed);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Stat down modifier overflow glitch")]
    public void Stat_down_modifier_overflow_glitch()
    {
        // https://www.youtube.com/watch?v=y2AOm7r39Jg
        const byte PROC = 84;
        // 342 -> 1026
        {
            var t = new BattleTest(
                [NoCrit, MinDamage, Hit, PROC, NoCrit, MinDamage, Hit],
                [new("Polypixel", "Mend", "Mind Crush") { Level = 58, StatExp = default }],
                [new("Cloneking", "Blank Mind", "Mend") { Level = 99, StatExp = new(65535, 65535, 65535, 65535, 12 * 12) }]);
            var log = t.ExpectedLog;
            t.Start();
            Assert.Equal(342, t.Active(Player.P2).Stats.Special);
            log.Add(new MoveEvent(P2(1), Move("Blank Mind"), P2(1)));
            log.Add(new BoostEvent(P2(1), BoostReason.Special, 2));
            log.Add(new MoveEvent(P1(1), Move("Mend"), P1(1)));
            log.Add(new FailEvent(P1(1), FailReason.None));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(684, t.Active(Player.P2).Stats.Special);
            Assert.Equal(2, t.Active(Player.P2).Boosts.Special);
            log.Add(new MoveEvent(P2(1), Move("Blank Mind"), P2(1)));
            log.Add(new BoostEvent(P2(1), BoostReason.Special, 2));
            log.Add(new MoveEvent(P1(1), Move("Mend"), P1(1)));
            log.Add(new FailEvent(P1(1), FailReason.None));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(999, t.Active(Player.P2).Stats.Special);
            Assert.Equal(4, t.Active(Player.P2).Boosts.Special);
            log.Add(new MoveEvent(P2(1), Move("Blank Mind"), P2(1)));
            log.Add(new FailEvent(P2(1), FailReason.None));
            log.Add(new MoveEvent(P1(1), Move("Mend"), P1(1)));
            log.Add(new FailEvent(P1(1), FailReason.None));
            log.Add(new TurnEvent(4));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(999, t.Active(Player.P2).Stats.Special);
            Assert.Equal(5, t.Active(Player.P2).Boosts.Special);
            log.Add(new MoveEvent(P2(1), Move("Mend"), P2(1)));
            log.Add(new FailEvent(P2(1), FailReason.None));
            log.Add(new MoveEvent(P1(1), Move("Mind Crush"), P2(1)));
            log.Add(new ResistedEvent(P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 2;
            log.Add(t.Damaged(P2(1)));
            log.Add(new BoostEvent(P2(1), BoostReason.Special, -1));
            log.Add(new TurnEvent(5));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
            Assert.Equal(1026, t.Active(Player.P2).Stats.Special);
            Assert.Equal(4, t.Active(Player.P2).Boosts.Special);
            log.Add(new MoveEvent(P2(1), Move("Mend"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp += 2;
            log.Add(t.Healed(P2(1)));
            log.Add(new MoveEvent(P1(1), Move("Mind Crush"), P2(1)));
            log.Add(new FatalGlitchEvent(P1(1), FatalGlitch.DivisionByZero));
            log.Add(new ResistedEvent(P2(1)));
            t.ExpectedCreature(P2(1)).Hp = 0;
            log.Add(t.Damaged(P2(1)));
            log.Add(new FaintEvent(P2(1), false));
            log.Add(new WinEvent(Player.P1));
            Assert.Equal(BattleResult.Win, t.Update(Choice.Move(2), Choice.Move(2)));
            // (255/256) * (236/256) * (1/39)
            t.Verify();
        }
        // 343 -> 1029
        {
            var t = new BattleTest(
                [NoCrit, MinDamage, Hit, PROC, NoCrit, MinDamage, Hit],
                [new("Polypixel", "Mend", "Mind Crush") { Level = 58, StatExp = default }],
                [new("Cloneking", "Blank Mind", "Mend") { StatExp = default }]);
            var log = t.ExpectedLog;
            t.Start();
            Assert.Equal(343, t.Active(Player.P2).Stats.Special);
            log.Add(new MoveEvent(P2(1), Move("Blank Mind"), P2(1)));
            log.Add(new BoostEvent(P2(1), BoostReason.Special, 2));
            log.Add(new MoveEvent(P1(1), Move("Mend"), P1(1)));
            log.Add(new FailEvent(P1(1), FailReason.None));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(686, t.Active(Player.P2).Stats.Special);
            Assert.Equal(2, t.Active(Player.P2).Boosts.Special);
            log.Add(new MoveEvent(P2(1), Move("Blank Mind"), P2(1)));
            log.Add(new BoostEvent(P2(1), BoostReason.Special, 2));
            log.Add(new MoveEvent(P1(1), Move("Mend"), P1(1)));
            log.Add(new FailEvent(P1(1), FailReason.None));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(999, t.Active(Player.P2).Stats.Special);
            Assert.Equal(4, t.Active(Player.P2).Boosts.Special);
            log.Add(new MoveEvent(P2(1), Move("Blank Mind"), P2(1)));
            log.Add(new FailEvent(P2(1), FailReason.None));
            log.Add(new MoveEvent(P1(1), Move("Mend"), P1(1)));
            log.Add(new FailEvent(P1(1), FailReason.None));
            log.Add(new TurnEvent(4));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(999, t.Active(Player.P2).Stats.Special);
            Assert.Equal(5, t.Active(Player.P2).Boosts.Special);
            log.Add(new MoveEvent(P2(1), Move("Mend"), P2(1)));
            log.Add(new FailEvent(P2(1), FailReason.None));
            log.Add(new MoveEvent(P1(1), Move("Mind Crush"), P2(1)));
            log.Add(new ResistedEvent(P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 2;
            log.Add(t.Damaged(P2(1)));
            log.Add(new BoostEvent(P2(1), BoostReason.Special, -1));
            log.Add(new TurnEvent(5));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
            Assert.Equal(1029, t.Active(Player.P2).Stats.Special);
            Assert.Equal(4, t.Active(Player.P2).Boosts.Special);
            log.Add(new MoveEvent(P2(1), Move("Mend"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp += 2;
            log.Add(t.Healed(P2(1)));
            log.Add(new MoveEvent(P1(1), Move("Mind Crush"), P2(1)));
            log.Add(new ResistedEvent(P2(1)));
            t.ExpectedCreature(P2(1)).Hp = 0;
            log.Add(t.Damaged(P2(1)));
            log.Add(new FaintEvent(P2(1), false));
            log.Add(new WinEvent(Player.P1));
            // Overflow means Cloneking gets KOed
            Assert.Equal(BattleResult.Win, t.Update(Choice.Move(2), Choice.Move(2)));
            t.Verify();
        }
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Division by 0")]
    [Source("core.asm:GetDamageVarsForPlayerAttack .scaleStats")]
    [Source("core.asm:GetDamageVarsForEnemyAttack")]
    public void Division_by_0()
    {
        // https://pkmn.cc/bulba-glitch-1#Division_by_0
        // https://www.youtube.com/watch?v=V6iUlyS8GMU
        // https://www.youtube.com/watch?v=fVtO_DKxIsI
        // Attack/Special > 255 vs. Defense/Special stat < 4.
        {
            var t = new BattleTest(
                [Hit, Hit, Miss, Miss, NoCrit, MinDamage, Hit],
                [new("Spikeshell", "Shriek") { Level = 65 }, new("Sporecrab", "Blade Dance", "Sap Bite")],
                [new("Squeakrat", "Tail Wag") { Level = 2, StatExp = default }]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Shriek"), P2(1)));
            log.Add(new BoostEvent(P2(1), BoostReason.Defense, -2));
            log.Add(new MoveEvent(P2(1), Move("Tail Wag"), P1(1)));
            log.Add(new BoostEvent(P1(1), BoostReason.Defense, -1));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            log.Add(t.Switched(P1(2)));
            log.Add(new MoveEvent(P2(1), Move("Tail Wag"), P1(2)));
            log.Add(new LastMissEvent());
            log.Add(new MissEvent(P2(1)));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Move(1)));
            log.Add(new MoveEvent(P1(2), Move("Blade Dance"), P1(2)));
            log.Add(new BoostEvent(P1(2), BoostReason.Attack, 2));
            log.Add(new MoveEvent(P2(1), Move("Tail Wag"), P1(2)));
            log.Add(new LastMissEvent());
            log.Add(new MissEvent(P2(1)));
            log.Add(new TurnEvent(4));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(576, t.Active(Player.P1).Stats.Attack);
            Assert.Equal(3, t.Active(Player.P2).Stats.Defense);
            log.Add(new MoveEvent(P1(2), Move("Sap Bite"), P2(1)));
            log.Add(new FatalGlitchEvent(P1(2), FatalGlitch.DivisionByZero));
            t.ExpectedCreature(P2(1)).Hp = 0;
            log.Add(t.Damaged(P2(1)));
            log.Add(new FaintEvent(P2(1), false));
            log.Add(new WinEvent(Player.P1));
            Assert.Equal(BattleResult.Win, t.Update(Choice.Move(2), Choice.Move(1)));
            // (255/256) * (241/256) * (1/39)
            t.Verify();
        }
        // Defense/Special stat is 512 or 513 + Reflect/Light Screen.
        {
            var t = new BattleTest(
                [NoCrit, MaxDamage, Hit, NoCrit, MaxDamage, Hit, Hit, NoCrit, MaxDamage, Hit],
                [new("Spikeshell", "Tuck In", "Mirror Wall") { Level = 64, StatExp = new(0, 0, 12 * 12, 0, 0) }],
                [new("Finchlet", "Breeze", "Grit Throw") { Level = 5, StatExp = default }]);
            var log = t.ExpectedLog;
            Assert.Equal(256, t.ActualAt(P1(1)).Stats.Defense);
            log.Add(new MoveEvent(P1(1), Move("Tuck In"), P1(1)));
            log.Add(new BoostEvent(P1(1), BoostReason.Defense, 1));
            log.Add(new MoveEvent(P2(1), Move("Breeze"), P1(1)));
            t.ExpectedCreature(P1(1)).Hp -= 3;
            log.Add(t.Damaged(P1(1)));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            log.Add(new MoveEvent(P1(1), Move("Tuck In"), P1(1)));
            log.Add(new BoostEvent(P1(1), BoostReason.Defense, 1));
            log.Add(new MoveEvent(P2(1), Move("Breeze"), P1(1)));
            t.ExpectedCreature(P1(1)).Hp -= 3;
            log.Add(t.Damaged(P1(1)));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(512, t.Active(Player.P1).Stats.Defense);
            log.Add(new MoveEvent(P1(1), Move("Mirror Wall"), P1(1)));
            log.Add(new StartEvent(P1(1), StartReason.Reflect));
            log.Add(new MoveEvent(P2(1), Move("Grit Throw"), P1(1)));
            log.Add(new BoostEvent(P1(1), BoostReason.Accuracy, -1));
            log.Add(new TurnEvent(4));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
            log.Add(new MoveEvent(P1(1), Move("Mirror Wall"), P1(1)));
            log.Add(new FailEvent(P1(1), FailReason.None));
            log.Add(new MoveEvent(P2(1), Move("Breeze"), P1(1)));
            log.Add(new FatalGlitchEvent(P2(1), FatalGlitch.DivisionByZero));
            t.ExpectedCreature(P1(1)).Hp -= 12;
            log.Add(t.Damaged(P1(1)));
            log.Add(new TurnEvent(5));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
            //  (255/256) * (228/256) * (1/39)
            t.Verify();
        }
        // Defense/Special stat >= 514 + Reflect/Light Screen.
        {
            var t = new BattleTest(
                [NoCrit, MaxDamage, Hit, NoCrit, MaxDamage, Hit, Hit, NoCrit, MaxDamage, Hit],
                [new("Spikeshell", "Tuck In", "Mirror Wall") { Level = 64, StatExp = new(0, 0, 20 * 20, 0, 0) }],
                [new("Finchlet", "Breeze", "Grit Throw") { Level = 5, StatExp = default }]);
            var log = t.ExpectedLog;
            Assert.Equal(257, t.ActualAt(P1(1)).Stats.Defense);
            log.Add(new MoveEvent(P1(1), Move("Tuck In"), P1(1)));
            log.Add(new BoostEvent(P1(1), BoostReason.Defense, 1));
            log.Add(new MoveEvent(P2(1), Move("Breeze"), P1(1)));
            t.ExpectedCreature(P1(1)).Hp -= 3;
            log.Add(t.Damaged(P1(1)));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            log.Add(new MoveEvent(P1(1), Move("Tuck In"), P1(1)));
            log.Add(new BoostEvent(P1(1), BoostReason.Defense, 1));
            log.Add(new MoveEvent(P2(1), Move("Breeze"), P1(1)));
            t.ExpectedCreature(P1(1)).Hp -= 3;
            log.Add(t.Damaged(P1(1)));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(514, t.Active(Player.P1).Stats.Defense);
            log.Add(new MoveEvent(P1(1), Move("Mirror Wall"), P1(1)));
            log.Add(new StartEvent(P1(1), StartReason.Reflect));
            log.Add(new MoveEvent(P2(1), Move("Grit Throw"), P1(1)));
            log.Add(new BoostEvent(P1(1), BoostReason.Accuracy, -1));
            log.Add(new TurnEvent(4));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
            log.Add(new MoveEvent(P1(1), Move("Mirror Wall"), P1(1)));
            log.Add(new FailEvent(P1(1), FailReason.None));
            log.Add(new MoveEvent(P2(1), Move("Breeze"), P1(1)));
            t.ExpectedCreature(P1(1)).Hp -= 12;
            log.Add(t.Damaged(P1(1)));
            log.Add(new TurnEvent(5));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
            t.Verify();
        }
    }
}
