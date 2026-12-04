// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Cartridge glitches with Bide.</summary>
public class BideGlitchTests
{
    private static readonly Choice Forced = Choice.Move(0);

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Bide residual bug")]
    public void Bide_residual_bug()
    {
        const byte BIDE_2 = 0;
        var t = new BattleTest(
            [Hit, Hit, BIDE_2, Hit, Hit],
            [new("Voltfox", "Parasite Seed", "Grudge Wait")],
            [new("Spinedig", "Bad Venom", "Body Toss") { Hp = 100 }, new("Bellmaw", "Sun Ray")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Parasite Seed"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.LeechSeed));
        log.Add(new MoveEvent(P2(1), Move("Bad Venom"), P1(1)));
        t.ExpectedCreature(P1(1)).Status = Status.Poison;
        log.Add(new StatusEvent(P1(1), t.ExpectedCreature(P1(1)).Status, StatusReason.None));
        t.ExpectedCreature(P2(1)).Hp -= 22;
        log.Add(t.Damaged(P2(1), DamageReason.LeechSeed));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        log.Add(new MoveEvent(P1(1), Move("Grudge Wait"), P1(1)));
        log.Add(new StartEvent(P1(1), StartReason.Bide));
        t.ExpectedCreature(P1(1)).Hp -= 20;
        log.Add(t.Damaged(P1(1), DamageReason.Poison));
        log.Add(new MoveEvent(P2(1), Move("Body Toss"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 100;
        log.Add(t.Damaged(P1(1)));
        t.ExpectedCreature(P2(1)).Hp -= 22;
        log.Add(t.Damaged(P2(1), DamageReason.LeechSeed));
        t.ExpectedCreature(P1(1)).Hp += 22;
        log.Add(t.Healed(P1(1), HealReason.Silent));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Bide));
        t.ExpectedCreature(P1(1)).Hp -= 40;
        log.Add(t.Damaged(P1(1), DamageReason.Poison));
        log.Add(new MoveEvent(P2(1), Move("Body Toss"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 100;
        log.Add(t.Damaged(P1(1)));
        t.ExpectedCreature(P2(1)).Hp -= 22;
        log.Add(t.Damaged(P2(1), DamageReason.LeechSeed));
        t.ExpectedCreature(P1(1)).Hp += 22;
        log.Add(t.Healed(P1(1), HealReason.Silent));
        log.Add(new TurnEvent(4));
        Choice choice = Choice.Move(0);
        Assert.Equal(BattleResult.Default, t.Update(choice, Choice.Move(2)));
        log.Add(new EndEvent(P1(1), EndReason.Bide));
        t.ExpectedCreature(P2(1)).Hp = 0;
        log.Add(t.Damaged(P2(1)));
        log.Add(new FaintEvent(P2(1), true));
        Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Pass, ChoiceType.Switch), t.Update(choice, Choice.Move(2)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Bide + Substitute bug")]
    public void Bide_Substitute_bug()
    {
        const byte BIDE_2 = 0;
        var t = new BattleTest(
            [BIDE_2, Hit, Hit],
            [new("Orbling", "Sonic Ping", "Decoy")],
            [new("Puffnurse", "Grudge Wait", "Flop")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Decoy"), P1(1)));
        log.Add(new StartEvent(P1(1), StartReason.Substitute));
        t.ExpectedCreature(P1(1)).Hp -= 70;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MoveEvent(P2(1), Move("Grudge Wait"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Bide));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        Assert.Equal(71, t.Active(Player.P1).Volatiles.SubstituteHp);
        log.Add(new MoveEvent(P1(1), Move("Sonic Ping"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 20;
        log.Add(t.Damaged(P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Bide));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Forced));
        Assert.Equal(71, t.Active(Player.P1).Volatiles.SubstituteHp);
        log.Add(new MoveEvent(P1(1), Move("Sonic Ping"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 20;
        log.Add(t.Damaged(P2(1)));
        log.Add(new EndEvent(P2(1), EndReason.Bide));
        log.Add(new EndEvent(P1(1), EndReason.Substitute));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Forced));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Bide damage accumulation glitches")]
    public void Bide_damage_accumulation_glitches()
    {
        // https://glitchcity.wiki/Bide_fainted_Pokémon_damage_accumulation_glitch
        // https://glitchcity.wiki/Bide_non-damaging_move/action_damage_accumulation_glitch
        // https://www.youtube.com/watch?v=IVxHGyNDW4g
        const byte BIDE_2 = 0;
        // Non-damaging move/action damage accumulation
        {
            var t = new BattleTest(
                [BIDE_2, NoCrit, MinDamage, Hit],
                [new("Swirlfist", "Wave Crash", "Flop") { Level = 40 }, new("Napbelly", "Nap") { Level = 80 }],
                [new("Puffnurse", "Grudge Wait") { Level = 80 }]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P2(1), Move("Grudge Wait"), P2(1)));
            log.Add(new StartEvent(P2(1), StartReason.Bide));
            log.Add(new MoveEvent(P1(1), Move("Wave Crash"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 18;
            log.Add(t.Damaged(P2(1)));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Bide));
            log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
            log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Forced));
            log.Add(t.Switched(P1(2)));
            log.Add(new EndEvent(P2(1), EndReason.Bide));
            t.ExpectedCreature(P1(2)).Hp -= 72;
            log.Add(t.Damaged(P1(2)));
            log.Add(new TurnEvent(4));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Forced));
            t.Verify();
        }
        // Fainted creature damage accumulation desync
        {
            var t = new BattleTest(
                [Hit, BIDE_2, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit],
                [new("Balloonfluff", "Flop", "Tri Beam") { Hp = 179 }, new("Napbelly", "Curl Up")],
                [new("Puffnurse", "Bad Venom", "Grudge Wait")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P2(1), Move("Bad Venom"), P1(1)));
            t.ExpectedCreature(P1(1)).Status = Status.Poison;
            log.Add(new StatusEvent(P1(1), t.ExpectedCreature(P1(1)).Status, StatusReason.None));
            log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
            log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
            t.ExpectedCreature(P1(1)).Hp -= 30;
            log.Add(t.Damaged(P1(1), DamageReason.Poison));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            log.Add(new MoveEvent(P2(1), Move("Grudge Wait"), P2(1)));
            log.Add(new StartEvent(P2(1), StartReason.Bide));
            log.Add(new MoveEvent(P1(1), Move("Tri Beam"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 191;
            log.Add(t.Damaged(P2(1)));
            t.ExpectedCreature(P1(1)).Hp -= 60;
            log.Add(t.Damaged(P1(1), DamageReason.Poison));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Bide));
            log.Add(new MoveEvent(P1(1), Move("Tri Beam"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 191;
            log.Add(t.Damaged(P2(1)));
            t.ExpectedCreature(P1(1)).Hp = 0;
            log.Add(t.Damaged(P1(1), DamageReason.Poison));
            log.Add(new FatalGlitchEvent(P2(1), FatalGlitch.BideDesync));
            log.Add(new FaintEvent(P1(1), true));
            Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Switch, ChoiceType.Pass), t.Update(Choice.Move(2), Choice.Move(0)));
            Assert.Equal(191, t.Active(Player.P2).Volatiles.State);
            t.Verify();
        }
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Disable + Bide bug")]
    public void Disable_Bide_bug()
    {
        const byte PAR_CAN = 255;
        const byte BIDE_3 = 255;
        const byte DISABLE_MOVE_1 = 0;
        const byte DISABLE_DURATION_5 = 4;
        var t = new BattleTest(
            [Hit, PAR_CAN, BIDE_3, Hit, DISABLE_MOVE_1, DISABLE_DURATION_5],
            [new("Orbling", "Stare Down", "Lockdown", "Flop")],
            [new("Boulderhog", "Grudge Wait", "Pebble Toss")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Stare Down"), P2(1)));
        t.ExpectedCreature(P2(1)).Status = Status.Paralysis;
        log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.None));
        log.Add(new MoveEvent(P2(1), Move("Grudge Wait"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Bide));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.True(t.Active(Player.P2).Volatiles.Bide);
        Assert.Equal(3, t.Active(Player.P2).Volatiles.Attacks);
        log.Add(new MoveEvent(P1(1), Move("Lockdown"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Disable, Move("Grudge Wait")));
        log.Add(new CantEvent(P2(1), CantReason.Disable, Move("Grudge Wait")));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Forced));
        Assert.Equal(4, t.Active(Player.P2).Volatiles.DisableTurns);
        Assert.True(t.Active(Player.P2).Volatiles.Bide);
        Assert.Equal(3, t.Active(Player.P2).Volatiles.Attacks);
        log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        log.Add(new CantEvent(P2(1), CantReason.Disable, Move("Grudge Wait")));
        log.Add(new TurnEvent(4));
        // Bide should not execute when Disabled
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(3), Forced));
        Assert.Equal(3, t.Active(Player.P2).Volatiles.DisableTurns);
        Assert.True(t.Active(Player.P2).Volatiles.Bide);
        Assert.Equal(3, t.Active(Player.P2).Volatiles.Attacks);
        log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        log.Add(new CantEvent(P2(1), CantReason.Disable, Move("Grudge Wait")));
        log.Add(new TurnEvent(5));
        // Disabled should trump paralysis
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(3), Forced));
        Assert.Equal(2, t.Active(Player.P2).Volatiles.DisableTurns);
        Assert.True(t.Active(Player.P2).Volatiles.Bide);
        Assert.Equal(3, t.Active(Player.P2).Volatiles.Attacks);
        t.Verify();
    }
}
