// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Cartridge glitches with Rage, Thrash and Petal Dance.</summary>
public class RageAndThrashGlitchTests
{
    private static readonly Choice Forced = Choice.Move(0);

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Rage + Substitute bug")]
    public void Rage_Substitute_bug()
    {
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, Crit, MaxDamage, Hit],
            [new("Balloonpuff", "Flop", "Bump")],
            [new("Shockbrute", "Decoy", "Fume")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Substitute));
        t.ExpectedCreature(P2(1)).Hp -= 83;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        log.Add(new MoveEvent(P2(1), Move("Fume"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 28;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Bump"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Substitute));
        log.Add(new BoostEvent(P2(1), BoostReason.Rage, 1));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        // (255/256) * (242/256) * (204/256) * (246/256) * (1/39) ** 2
        Assert.Equal(1, t.Active(Player.P2).Boosts.Attack);
        log.Add(new MoveEvent(P2(1), Move("Fume"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 42;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Bump"), P2(1)));
        log.Add(new CritEvent(P2(1)));
        log.Add(new EndEvent(P2(1), EndReason.Substitute));
        log.Add(new BoostEvent(P2(1), BoostReason.Rage, 1));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Forced));
        // (255/256) * (242/256) * (204/256) * (10/256) * (1/39) ** 2
        Assert.Equal(2, t.Active(Player.P2).Boosts.Attack);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Rage stat modification error bug")]
    public void Rage_stat_modification_error_bug()
    {
        const byte PAR_CAN = 255;
        var t = new BattleTest(
            [Hit, PAR_CAN, Hit, PAR_CAN, NoCrit, MinDamage, Hit, PAR_CAN, Hit],
            [new("Blazewing", "Stare Down", "Fume")],
            [new("Burrowpaw", "Numb Dust", "Body Toss")]);
        var log = t.ExpectedLog;
        t.Start();
        Assert.Equal(298, t.Active(Player.P1).Stats.Speed);
        Assert.Equal(178, t.Active(Player.P2).Stats.Speed);
        log.Add(new MoveEvent(P1(1), Move("Stare Down"), P2(1)));
        t.ExpectedCreature(P2(1)).Status = Status.Paralysis;
        log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.None));
        log.Add(new MoveEvent(P2(1), Move("Numb Dust"), P1(1)));
        t.ExpectedCreature(P1(1)).Status = Status.Paralysis;
        log.Add(new StatusEvent(P1(1), t.ExpectedCreature(P1(1)).Status, StatusReason.None));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(74, t.Active(Player.P1).Stats.Speed);
        Assert.Equal(44, t.Active(Player.P2).Stats.Speed);
        log.Add(new MoveEvent(P1(1), Move("Fume"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 15;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Body Toss"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 100;
        log.Add(t.Damaged(P1(1)));
        log.Add(new BoostEvent(P1(1), BoostReason.Rage, 1));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        // (3/4) ** 2 * (255/256) ** 2 * (206/256) * (1/39)
        Assert.Equal(74, t.Active(Player.P1).Stats.Speed);
        Assert.Equal(11, t.Active(Player.P2).Stats.Speed);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Rage and Thrash / Petal Dance accuracy bug")]
    public void Rage_and_Thrash_Petal_Dance_accuracy_bug()
    {
        // https://www.youtube.com/watch?v=NC5gbJeExbs
        const byte THRASH_4 = 255;
        const byte HIT_255 = 254;
        const byte HIT_168 = 167;
        const byte MISS_84 = 84;
        var t = new BattleTest(
            [THRASH_4, NoCrit, MinDamage, HIT_255, NoCrit, MinDamage, HIT_168, NoCrit, MinDamage, MISS_84],
            [new("Hornking", "Rampage")],
            [new("Stonecoil", "Blur Step")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Rampage"), P2(1)));
        log.Add(new ResistedEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 22;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Blur Step"), P2(1)));
        log.Add(new BoostEvent(P2(1), BoostReason.Evasion, 1));
        log.Add(new TurnEvent(2));
        // 255 -> 168
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        log.Add(new MoveEvent(P1(1), Move("Rampage"), P2(1)));
        log.Add(new ResistedEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 22;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Blur Step"), P2(1)));
        log.Add(new BoostEvent(P2(1), BoostReason.Evasion, 1));
        log.Add(new TurnEvent(3));
        // 168 -> 84
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(1)));
        log.Add(new MoveEvent(P1(1), Move("Rampage"), P2(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P1(1)));
        log.Add(new MoveEvent(P2(1), Move("Blur Step"), P2(1)));
        log.Add(new BoostEvent(P2(1), BoostReason.Evasion, 1));
        log.Add(new TurnEvent(4));
        // should miss!
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(1)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Thrashing + Substitute bugs")]
    public void Thrashing_Substitute_bugs()
    {
        const byte THRASH_3 = 0;
        // Thrash should lock the user into the move even if it hits a Substitute
        // Fixed by smogon/pokemon-showdown#8963
        {
            var t = new BattleTest(
                [THRASH_3, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit],
                [new("Hornking", "Rampage", "Static Pulse") { Level = 50 }],
                [new("Rotbloom", "Decoy", "Flop")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
            log.Add(new StartEvent(P2(1), StartReason.Substitute));
            t.ExpectedCreature(P2(1)).Hp -= 88;
            int subhp = 89;
            log.Add(t.Damaged(P2(1)));
            log.Add(new MoveEvent(P1(1), Move("Rampage"), P2(1)));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Substitute));
            subhp -= 18;
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(subhp, t.Active(Player.P2).Volatiles.SubstituteHp);
            Assert.Equal([Forced], t.Choices(Player.P1));
            log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
            log.Add(new MoveEvent(P1(1), Move("Rampage"), P2(1)));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Substitute));
            subhp -= 18;
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(2)));
            Assert.Equal(subhp, t.Active(Player.P2).Volatiles.SubstituteHp);
            t.Verify();
        }
        // Thrash should lock the user into the move even if it breaks a Substitute
        // Fixed by smogon/pokemon-showdown#9315
        {
            var t = new BattleTest(
                [THRASH_3, NoCrit, MaxDamage, Hit, NoCrit, MinDamage, Hit],
                [new("Hornking", "Rampage", "Static Pulse")],
                [new("Psyling", "Decoy", "Flop")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
            log.Add(new StartEvent(P2(1), StartReason.Substitute));
            t.ExpectedCreature(P2(1)).Hp -= 63;
            log.Add(t.Damaged(P2(1)));
            log.Add(new MoveEvent(P1(1), Move("Rampage"), P2(1)));
            log.Add(new EndEvent(P2(1), EndReason.Substitute));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal([Forced], t.Choices(Player.P1));
            log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
            log.Add(new MoveEvent(P1(1), Move("Rampage"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 142;
            log.Add(t.Damaged(P2(1)));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(2)));
            t.Verify();
        }
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Thrashing speed tie bug")]
    public void Thrashing_speed_tie_bug()
    {
        const byte TIE_1 = 0;
        const byte THRASH_4 = 255;
        var t = new BattleTest(
            [TIE_1, THRASH_4, NoCrit, MinDamage, Hit, TIE_1, NoCrit, MinDamage, Hit],
            [new("Wyrmling", "Rampage")],
            [new("Rotbloom", "Flop")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Rampage"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 55;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        log.Add(new MoveEvent(P1(1), Move("Rampage"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 55;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(1)));
        t.Verify();
    }
}
