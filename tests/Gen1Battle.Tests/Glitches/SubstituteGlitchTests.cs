// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Cartridge glitches with Substitute.</summary>
public class SubstituteGlitchTests
{
    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Substitute HP drain bug")]
    public void Substitute_HP_drain_bug()
    {
        // https://pkmn.cc/bulba-glitch-1#Substitute_HP_drain_bug
        // https://glitchcity.wiki/Substitute_drain_move_not_missing_glitch
        {
            var t = new BattleTest(
                [NoCrit, MinDamage, Hit, Hit, NoCrit, MinDamage, Hit],
                [new("Dustwing", "Deep Sip")],
                [new("Voltfox", "Decoy", "Sonic Ping")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
            log.Add(new StartEvent(P2(1), StartReason.Substitute));
            t.ExpectedCreature(P2(1)).Hp -= 83;
            log.Add(t.Damaged(P2(1)));
            log.Add(new MoveEvent(P1(1), Move("Deep Sip"), P2(1)));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Substitute));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            log.Add(new MoveEvent(P2(1), Move("Sonic Ping"), P1(1)));
            t.ExpectedCreature(P1(1)).Hp -= 20;
            log.Add(t.Damaged(P1(1)));
            log.Add(new MoveEvent(P1(1), Move("Deep Sip"), P2(1)));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Substitute));
            t.ExpectedCreature(P1(1)).Hp += 12;
            log.Add(t.Healed(P1(1), HealReason.Drain, P2(1)));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
            t.Verify();
        }
        // Pokémon Showdown incorrectly still heals if the attack did 0 damage
        {
            var t = new BattleTest(
                [NoCrit, MinDamage],
                [new("Burrowpaw", "Sip") { Level = 1, Hp = 1 }],
                [new("Bloomback", "Decoy")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
            log.Add(new StartEvent(P2(1), StartReason.Substitute));
            t.ExpectedCreature(P2(1)).Hp -= 90;
            log.Add(t.Damaged(P2(1)));
            log.Add(new MoveEvent(P1(1), Move("Sip"), P2(1)));
            log.Add(new LastMissEvent());
            log.Add(new MissEvent(P1(1)));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(91, t.Active(Player.P2).Volatiles.SubstituteHp);
            t.Verify();
        }
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Substitute 1/4 HP glitch")]
    public void Substitute_1_4_HP_glitch()
    {
        // https://glitchcity.wiki/Substitute_%C2%BC_HP_glitch
        var t = new BattleTest(
            [],
            [new("Finchlet", "Decoy") { Level = 3, Hp = 4, StatExp = default }, new("Sparkmouse", "Decoy") { Level = 6, Hp = 5, StatExp = default }],
            [new("Squeakrat", "Steady Breath") { Level = 4, StatExp = default }]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P2(1), Move("Steady Breath"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.FocusEnergy));
        log.Add(new MoveEvent(P1(1), Move("Decoy"), P1(1)));
        log.Add(new StartEvent(P1(1), StartReason.Substitute));
        t.ExpectedCreature(P1(1)).Hp = 0;
        log.Add(t.Damaged(P1(1)));
        log.Add(new FaintEvent(P1(1), true));
        Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Switch, ChoiceType.Pass), t.Update(Choice.Move(1), Choice.Move(1)));
        log.Add(t.Switched(P1(2)));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Pass));
        log.Add(new MoveEvent(P1(2), Move("Decoy"), P1(2)));
        log.Add(new StartEvent(P1(2), StartReason.Substitute));
        t.ExpectedCreature(P1(2)).Hp = 0;
        log.Add(t.Damaged(P1(2)));
        log.Add(new FaintEvent(P1(2), false));
        log.Add(new WinEvent(Player.P2));
        // Due to rounding, this should also cause the 1/4 HP glitch
        Assert.Equal(BattleResult.Lose, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Substitute + Confusion glitch")]
    public void Substitute_Confusion_glitch()
    {
        // https://pkmn.cc/bulba-glitch-1#Substitute_.2B_Confusion_glitch
        // https://glitchcity.wiki/Confusion_and_Substitute_glitch
        const byte CFZ_5 = 255;
        const byte CFZ_CAN = 0;
        const byte CFZ_CANT = 255;
        // Confused creature has Substitute
        {
            var t = new BattleTest(
                [Hit, CFZ_5, CFZ_CAN, CFZ_CANT, CFZ_CANT],
                [new("Leafling", "Decoy", "Snarl", "Stiffen") { Level = 6 }],
                [new("Squeakbat", "Sonic Whine") { Level = 10 }]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P2(1), Move("Sonic Whine"), P1(1)));
            log.Add(new StartEvent(P1(1), StartReason.Confusion));
            log.Add(new ActivateEvent(P1(1), ActivateReason.Confusion));
            log.Add(new MoveEvent(P1(1), Move("Decoy"), P1(1)));
            log.Add(new StartEvent(P1(1), StartReason.Substitute));
            t.ExpectedCreature(P1(1)).Hp -= 6;
            log.Add(t.Damaged(P1(1)));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(7, t.Active(Player.P1).Volatiles.SubstituteHp);
            log.Add(new MoveEvent(P2(1), Move("Sonic Whine"), P1(1)));
            log.Add(new FailEvent(P1(1), FailReason.None));
            log.Add(new ActivateEvent(P1(1), ActivateReason.Confusion));
            log.Add(new TurnEvent(3));
            // If Substitute is up, opponent's sub takes damage for Confusion self-hit or 0 damage
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
            // (140/256) * (3/4) * (1/2) vs. (3/4) * (1/2)
            Assert.Equal(7, t.Active(Player.P1).Volatiles.SubstituteHp);
            log.Add(new MoveEvent(P2(1), Move("Sonic Whine"), P1(1)));
            log.Add(new FailEvent(P1(1), FailReason.None));
            log.Add(new ActivateEvent(P1(1), ActivateReason.Confusion));
            log.Add(new TurnEvent(4));
            // Pokémon Showdown incorrectly applies damage to the confused creature's sub when
            // selecting a self-targeting move
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(3), Choice.Move(1)));
            // (140/256) * (2/3) * (1/2) vs.  (2/3) * (1/2)
            Assert.Equal(7, t.Active(Player.P1).Volatiles.SubstituteHp);
            t.Verify();
        }
        // Both creature have Substitutes
        {
            var t = new BattleTest(
                [NoCrit, MinDamage, Hit, Hit, CFZ_5, CFZ_CANT, CFZ_CAN, CFZ_CANT],
                [new("Leafling", "Decoy", "Bump") { Level = 6 }],
                [new("Squeakbat", "Sonic Whine", "Decoy") { Level = 10 }]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
            log.Add(new StartEvent(P2(1), StartReason.Substitute));
            t.ExpectedCreature(P2(1)).Hp -= 9;
            log.Add(t.Damaged(P2(1)));
            log.Add(new MoveEvent(P1(1), Move("Bump"), P2(1)));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Substitute));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
            Assert.Equal(7, t.Active(Player.P2).Volatiles.SubstituteHp);
            log.Add(new MoveEvent(P2(1), Move("Sonic Whine"), P1(1)));
            log.Add(new StartEvent(P1(1), StartReason.Confusion));
            log.Add(new ActivateEvent(P1(1), ActivateReason.Confusion));
            t.ExpectedCreature(P1(1)).Hp -= 5;
            log.Add(t.Damaged(P1(1), DamageReason.Confusion));
            log.Add(new TurnEvent(3));
            // Opponent's sub doesn't take damage because confused user doesn't have one
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
            Assert.Equal(7, t.Active(Player.P2).Volatiles.SubstituteHp);
            log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
            log.Add(new FailEvent(P2(1), FailReason.Substitute));
            log.Add(new ActivateEvent(P1(1), ActivateReason.Confusion));
            log.Add(new MoveEvent(P1(1), Move("Decoy"), P1(1)));
            log.Add(new StartEvent(P1(1), StartReason.Substitute));
            t.ExpectedCreature(P1(1)).Hp -= 6;
            log.Add(t.Damaged(P1(1)));
            log.Add(new TurnEvent(4));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
            Assert.Equal(7, t.Active(Player.P1).Volatiles.SubstituteHp);
            Assert.Equal(7, t.Active(Player.P2).Volatiles.SubstituteHp);
            log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
            log.Add(new FailEvent(P2(1), FailReason.Substitute));
            log.Add(new ActivateEvent(P1(1), ActivateReason.Confusion));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Substitute));
            log.Add(new TurnEvent(5));
            // Opponent's sub takes damage for Confusion self-hit if both have one
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
            Assert.Equal(7, t.Active(Player.P1).Volatiles.SubstituteHp);
            Assert.Equal(2, t.Active(Player.P2).Volatiles.SubstituteHp);
            t.Verify();
        }
    }
}
