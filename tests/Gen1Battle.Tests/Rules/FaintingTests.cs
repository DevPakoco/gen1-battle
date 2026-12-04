// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Fainting and the end of a battle.</summary>
public class FaintingTests
{
    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: fainting (single)")]
    [Source("core.asm:HandleEnemyMonFainted")]
    [Source("core.asm:HandlePlayerMonFainted")]
    [Source("core.asm:MoveHitTest .swiftCheck")]
    public void Fainting_single()
    {
        const byte BRN = Status.Burn;
        // Switch
        {
            var t = new BattleTest(
                [Hit, NoCrit, MaxDamage, Hit],
                [new("Bloomback", "Parasite Seed")],
                [new("Drowsyhog", "Water Shot") { Hp = 1 }, new("Wyrmling", "Wyrm Fury")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Parasite Seed"), P2(1)));
            log.Add(new StartEvent(P2(1), StartReason.LeechSeed));
            log.Add(new MoveEvent(P2(1), Move("Water Shot"), P1(1)));
            log.Add(new ResistedEvent(P1(1)));
            t.ExpectedCreature(P1(1)).Hp -= 15;
            log.Add(t.Damaged(P1(1)));
            t.ExpectedCreature(P2(1)).Hp = 0;
            log.Add(t.Damaged(P2(1), DamageReason.LeechSeed));
            t.ExpectedCreature(P1(1)).Hp += 15;
            log.Add(t.Healed(P1(1), HealReason.Silent));
            log.Add(new FaintEvent(P2(1), true));
            Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Pass, ChoiceType.Switch), t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal([Choice.Pass], t.Choices(Player.P1, ChoiceType.Pass));
            Assert.Equal([Choice.Switch(2)], t.Choices(Player.P2, ChoiceType.Switch));
            t.Verify();
        }
        // Win
        {
            var t = new BattleTest(
                [Hit],
                [new("Wyrmling", "Wyrm Fury") { Hp = 1, Status = BRN }],
                [new("Drowsyhog", "Water Shot") { Hp = 1 }]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Wyrm Fury"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp = 0;
            log.Add(t.Damaged(P2(1)));
            log.Add(new FaintEvent(P2(1), false));
            log.Add(new WinEvent(Player.P1));
            Assert.Equal(BattleResult.Win, t.Update(Choice.Move(1), Choice.Move(1)));
            t.Verify();
        }
        // Lose
        {
            var t = new BattleTest(
                [NoCrit, MinDamage, Hit],
                [new("Voltfox", "Star Shot") { Hp = 1 }],
                [new("Wyrmling", "Wyrm Fury") { Status = BRN }]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Star Shot"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 53;
            log.Add(t.Damaged(P2(1)));
            log.Add(new MoveEvent(P2(1), Move("Wyrm Fury"), P1(1)));
            t.ExpectedCreature(P1(1)).Hp = 0;
            log.Add(t.Damaged(P1(1)));
            log.Add(new FaintEvent(P1(1), false));
            log.Add(new WinEvent(Player.P2));
            Assert.Equal(BattleResult.Lose, t.Update(Choice.Move(1), Choice.Move(1)));
            t.Verify();
        }
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: fainting (double)")]
    public void Fainting_double()
    {
        // Switch
        {
            var t = new BattleTest(
                [Crit, MaxDamage, Hit],
                [new("Smogtwin", "Big Bang") { Hp = 1 }, new("Smogball", "Blow Up")],
                [new("Stingworm", "Venom Jab") { Hp = 1 }, new("Leafgrub", "Silk Spray")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Big Bang"), P2(1)));
            t.ExpectedCreature(P1(1)).Hp = 0;
            log.Add(new CritEvent(P2(1)));
            t.ExpectedCreature(P2(1)).Hp = 0;
            log.Add(t.Damaged(P2(1)));
            log.Add(new FaintEvent(P2(1), false));
            log.Add(new FaintEvent(P1(1), true));
            Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Switch, ChoiceType.Switch), t.Update(Choice.Move(1), Choice.Move(1)));
            log.Add(t.Switched(P1(2)));
            log.Add(t.Switched(P2(2)));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Switch(2)));
            t.Verify();
        }
        // Switch (boosted)
        {
            var t = new BattleTest(
                [NoCrit, MaxDamage, Hit],
                [new("Leekwing", "Quickstep", "Flop"), new("Bonepup", "Bone Whack")],
                [new("Emberclaw", "Flop", "Big Bang"), new("Sparkmouse", "Wave Crash")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
            log.Add(new MoveEvent(P1(1), Move("Quickstep"), P1(1)));
            log.Add(new BoostEvent(P1(1), BoostReason.Speed, 2));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(2, t.Active(Player.P1).Boosts.Speed);
            log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
            log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
            log.Add(new MoveEvent(P2(1), Move("Big Bang"), P1(1)));
            t.ExpectedCreature(P2(1)).Hp = 0;
            t.ExpectedCreature(P1(1)).Hp = 0;
            log.Add(t.Damaged(P1(1)));
            log.Add(new FaintEvent(P1(1), false));
            log.Add(new FaintEvent(P2(1), true));
            Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Switch, ChoiceType.Switch), t.Update(Choice.Move(2), Choice.Move(2)));
            log.Add(t.Switched(P1(2)));
            log.Add(t.Switched(P2(2)));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Switch(2)));
            t.Verify();
        }
        // Switch (paralyzed)
        {
            const byte PAR_CAN = 255;
            var t = new BattleTest(
                [Hit, PAR_CAN, NoCrit, MaxDamage, Hit],
                [new("Leekwing", "Static Pulse", "Flop"), new("Bonepup", "Bone Whack")],
                [new("Emberclaw", "Flop", "Big Bang"), new("Sparkmouse", "Wave Crash")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
            log.Add(new MoveEvent(P1(1), Move("Static Pulse"), P2(1)));
            t.ExpectedCreature(P2(1)).Status = Status.Paralysis;
            log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.None));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(t.ExpectedCreature(P2(1)).Status, t.ActualAt(P2(1)).Status);
            log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
            log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
            log.Add(new MoveEvent(P2(1), Move("Big Bang"), P1(1)));
            t.ExpectedCreature(P2(1)).Status = 0;
            t.ExpectedCreature(P2(1)).Hp = 0;
            t.ExpectedCreature(P1(1)).Hp = 0;
            log.Add(t.Damaged(P1(1)));
            log.Add(new FaintEvent(P1(1), false));
            log.Add(new FaintEvent(P2(1), true));
            Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Switch, ChoiceType.Switch), t.Update(Choice.Move(2), Choice.Move(2)));
            log.Add(t.Switched(P1(2)));
            log.Add(t.Switched(P2(2)));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Switch(2)));
            t.Verify();
        }
        // Tie
        {
            var t = new BattleTest(
                [Crit, MaxDamage, Hit],
                [new("Smogtwin", "Big Bang") { Hp = 1 }],
                [new("Stingworm", "Venom Jab") { Hp = 1 }]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Big Bang"), P2(1)));
            t.ExpectedCreature(P1(1)).Hp = 0;
            log.Add(new CritEvent(P2(1)));
            t.ExpectedCreature(P2(1)).Hp = 0;
            log.Add(t.Damaged(P2(1)));
            log.Add(new FaintEvent(P2(1), false));
            log.Add(new FaintEvent(P1(1), false));
            log.Add(new TieEvent());
            Assert.Equal(BattleResult.Tie, t.Update(Choice.Move(1), Choice.Move(1)));
            t.Verify();
        }
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: fainting (single)")]
    [Source("core.asm:HandleEnemyMonFainted")]
    public void Fainting_clears_volatiles_and_last_used_moves()
    {
        var t = new BattleTest(
            [Hit],
            [new("Wyrmling", "Wyrm Fury")],
            [new("Drowsyhog", "Water Shot") { Hp = 1 }, new("Wyrmling", "Wyrm Fury")]);

        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Wyrm Fury"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp = 0;
        t.ExpectedLog.Add(t.Damaged(P2(1)));
        t.ExpectedLog.Add(new FaintEvent(P2(1), true));

        Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Pass, ChoiceType.Switch), t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(new[] { Choice.Pass }, t.Choices(Player.P1, ChoiceType.Pass));
        Assert.Equal(new[] { Choice.Switch(2) }, t.Choices(Player.P2, ChoiceType.Switch));

        // Fainting clears the creature's volatiles and status and both sides' last used move.
        Assert.Equal(default, t.Battle.GetSide(Player.P2).Active.Volatiles);
        Assert.Equal(0, t.Battle.GetSide(Player.P1).LastUsedMove);

        t.ExpectedLog.Add(t.Switched(P2(2)));
        t.ExpectedLog.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Pass, Choice.Switch(2)));
        t.Verify();
    }
}
