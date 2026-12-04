// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Cartridge glitches with status conditions.</summary>
public class StatusGlitchTests
{
    private static readonly Choice Forced = Choice.Move(0);

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Confusion self-hit bug")]
    [Source("core.asm:HandleSelfConfusionDamage")]
    public void Confusion_self_hit_bug()
    {
        const byte CFZ_5 = 255;
        const byte CFZ_CANT = 255;
        var t = new BattleTest(
            [Hit, CFZ_5, CFZ_CANT, CFZ_CANT],
            [new("Voltfox", "Dizzy Light", "Mirror Wall")],
            [new("Blazehound", "Flame Jet") { Level = 97, Dvs = new(1, 3, 15, 15), StatExp = new(18 * 18, 159 * 159, 30 * 30, 65535, 65535) }]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Dizzy Light"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Confusion));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Confusion));
        t.ExpectedCreature(P2(1)).Hp -= 49;
        log.Add(t.Damaged(P2(1), DamageReason.Confusion));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        log.Add(new MoveEvent(P1(1), Move("Mirror Wall"), P1(1)));
        log.Add(new StartEvent(P1(1), StartReason.Reflect));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Confusion));
        t.ExpectedCreature(P2(1)).Hp -= 25;
        log.Add(t.Damaged(P2(1), DamageReason.Confusion));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Toxic counter glitches")]
    public void Toxic_counter_glitches()
    {
        // https://pkmn.cc/bulba-glitch-1#Toxic_counter_glitches
        // https://glitchcity.wiki/Leech_Seed_and_Toxic_stacking
        const byte BRN = 76;
        var t = new BattleTest(
            [Hit, Hit, NoCrit, MinDamage, Hit, BRN],
            [new("Bloomback", "Bad Venom", "Parasite Seed", "Flop", "Blaze Blast")],
            [new("Moonbell", "Flop", "Nap") { Hp = 392 }]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Bad Venom"), P2(1)));
        log.Add(new StatusEvent(P2(1), Status.Poison, StatusReason.None));
        log.Add(new MoveEvent(P2(1), Move("Nap"), P2(1)));
        log.Add(new StatusEvent(P2(1), Status.Sleep(2), StatusReason.From, Move("Nap")));
        t.ExpectedCreature(P2(1)).Hp += 1;
        t.ExpectedCreature(P2(1)).Status = Status.Sleep(2);
        log.Add(t.Healed(P2(1), HealReason.Silent));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        Assert.Equal(0, t.Active(Player.P2).Volatiles.ToxicCounter);
        log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        log.Add(new CantEvent(P2(1), CantReason.Sleep));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(3), Forced));
        Assert.Equal(0, t.Active(Player.P2).Volatiles.ToxicCounter);
        log.Add(new MoveEvent(P1(1), Move("Parasite Seed"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.LeechSeed));
        t.ExpectedCreature(P2(1)).Status = 0;
        log.Add(new CureStatusEvent(P2(1), Status.Sleep(1), CureStatusReason.Message));
        t.ExpectedCreature(P2(1)).Hp -= 24;
        log.Add(t.Damaged(P2(1), DamageReason.LeechSeed));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Forced));
        Assert.Equal(1, t.Active(Player.P2).Volatiles.ToxicCounter);
        log.Add(new MoveEvent(P1(1), Move("Blaze Blast"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 96;
        log.Add(t.Damaged(P2(1)));
        t.ExpectedCreature(P2(1)).Status = Status.Burn;
        log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.None));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        t.ExpectedCreature(P2(1)).Hp -= 48;
        log.Add(t.Damaged(P2(1), DamageReason.Burn));
        t.ExpectedCreature(P2(1)).Hp -= 72;
        log.Add(t.Damaged(P2(1), DamageReason.LeechSeed));
        log.Add(new TurnEvent(5));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(4), Choice.Move(1)));
        Assert.Equal(3, t.Active(Player.P2).Volatiles.ToxicCounter);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Poison/Burn animation with 0 HP")]
    public void Poison_Burn_animation_with_0_HP()
    {
        // https://pkmn.cc/bulba/List_of_graphical_quirks_(Generation_I)
        // Faint from Recoil (no healing on Pokémon Showdown)
        {
            var t = new BattleTest(
                [Hit, Hit, NoCrit, MaxDamage, Hit],
                [new("Leafsprout", "Bad Venom", "Parasite Seed") { Hp = 137 }, new("Spinebuck", "Horn Jab")],
                [new("Balloonfluff", "Flop", "Reckless Ram") { Hp = 60 }, new("Spinebuck", "Twin Kick")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Bad Venom"), P2(1)));
            t.ExpectedCreature(P2(1)).Status = Status.Poison;
            log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.None));
            log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
            t.ExpectedCreature(P2(1)).Hp -= 30;
            log.Add(t.Damaged(P2(1), DamageReason.Poison));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(1, t.Active(Player.P2).Volatiles.ToxicCounter);
            log.Add(new MoveEvent(P1(1), Move("Parasite Seed"), P2(1)));
            log.Add(new StartEvent(P2(1), StartReason.LeechSeed));
            log.Add(new MoveEvent(P2(1), Move("Reckless Ram"), P1(1)));
            t.ExpectedCreature(P1(1)).Hp -= 136;
            log.Add(t.Damaged(P1(1)));
            t.ExpectedCreature(P2(1)).Hp -= 30;
            log.Add(t.Damaged(P2(1), DamageReason.RecoilOf, P1(1)));
            log.Add(t.Damaged(P2(1), DamageReason.Poison));
            t.ExpectedCreature(P1(1)).Hp += 90;
            log.Add(t.Healed(P1(1), HealReason.Silent));
            log.Add(new FaintEvent(P2(1), true));
            Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Pass, ChoiceType.Switch), t.Update(Choice.Move(2), Choice.Move(2)));
            t.Verify();
        }
        // Faint from Crash (no healing on Pokémon Showdown)
        {
            var t = new BattleTest(
                [Hit, Hit, NoCrit, MaxDamage, Miss],
                [new("Leafsprout", "Bad Venom", "Parasite Seed") { Hp = 1 }, new("Spinebuck", "Horn Jab")],
                [new("Balloonfluff", "Flop", "Hop Kick") { Hp = 31 }, new("Spinebuck", "Twin Kick")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Bad Venom"), P2(1)));
            t.ExpectedCreature(P2(1)).Status = Status.Poison;
            log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.None));
            log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
            t.ExpectedCreature(P2(1)).Hp -= 30;
            log.Add(t.Damaged(P2(1), DamageReason.Poison));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(1, t.Active(Player.P2).Volatiles.ToxicCounter);
            log.Add(new MoveEvent(P1(1), Move("Parasite Seed"), P2(1)));
            log.Add(new StartEvent(P2(1), StartReason.LeechSeed));
            log.Add(new MoveEvent(P2(1), Move("Hop Kick"), P1(1)));
            log.Add(new LastMissEvent());
            log.Add(new MissEvent(P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 1;
            log.Add(t.Damaged(P2(1)));
            log.Add(t.Damaged(P2(1), DamageReason.Poison));
            t.ExpectedCreature(P1(1)).Hp += 90;
            log.Add(t.Healed(P1(1), HealReason.Silent));
            log.Add(new FaintEvent(P2(1), true));
            Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Pass, ChoiceType.Switch), t.Update(Choice.Move(2), Choice.Move(2)));
            t.Verify();
        }
        // Faint from Toxic (heals on Pokémon Showdown)
        {
            var t = new BattleTest(
                [Hit, Hit],
                [new("Leafsprout", "Bad Venom", "Parasite Seed") { Hp = 1 }, new("Spinebuck", "Horn Jab")],
                [new("Balloonfluff", "Flop", "Reckless Ram") { Hp = 60 }, new("Spinebuck", "Twin Kick")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Bad Venom"), P2(1)));
            t.ExpectedCreature(P2(1)).Status = Status.Poison;
            log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.None));
            log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
            t.ExpectedCreature(P2(1)).Hp -= 30;
            log.Add(t.Damaged(P2(1), DamageReason.Poison));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(1, t.Active(Player.P2).Volatiles.ToxicCounter);
            log.Add(new MoveEvent(P1(1), Move("Parasite Seed"), P2(1)));
            log.Add(new StartEvent(P2(1), StartReason.LeechSeed));
            log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
            t.ExpectedCreature(P2(1)).Hp -= 30;
            log.Add(t.Damaged(P2(1), DamageReason.Poison));
            t.ExpectedCreature(P1(1)).Hp += 90;
            log.Add(t.Healed(P1(1), HealReason.Silent));
            log.Add(new FaintEvent(P2(1), true));
            Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Pass, ChoiceType.Switch), t.Update(Choice.Move(2), Choice.Move(1)));
            t.Verify();
        }
        // Faint from confusion self-hit (heals on Pokémon Showdown)
        {
            const byte CFZ_5 = 255;
            const byte CFZ_CANT = 255;
            var t = new BattleTest(
                [Hit, CFZ_5, CFZ_CANT, Hit, CFZ_CANT],
                [new("Leafsprout", "Dizzy Light", "Parasite Seed") { Hp = 1 }, new("Spinebuck", "Horn Jab")],
                [new("Balloonfluff", "Flop", "Reckless Ram") { Hp = 50 }, new("Spinebuck", "Twin Kick")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Dizzy Light"), P2(1)));
            log.Add(new StartEvent(P2(1), StartReason.Confusion));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Confusion));
            t.ExpectedCreature(P2(1)).Hp -= 44;
            log.Add(t.Damaged(P2(1), DamageReason.Confusion));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            log.Add(new MoveEvent(P1(1), Move("Parasite Seed"), P2(1)));
            log.Add(new StartEvent(P2(1), StartReason.LeechSeed));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Confusion));
            t.ExpectedCreature(P2(1)).Hp -= 6;
            log.Add(t.Damaged(P2(1), DamageReason.Confusion));
            t.ExpectedCreature(P1(1)).Hp += 30;
            log.Add(t.Healed(P1(1), HealReason.Silent));
            log.Add(new FaintEvent(P2(1), true));
            Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Pass, ChoiceType.Switch), t.Update(Choice.Move(2), Choice.Move(1)));
            t.Verify();
        }
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Flinch persistence bug")]
    [Source("core.asm:MainInBattleLoop")]
    public void Flinch_is_cleared_when_the_next_move_is_picked()
    {
        var t = new BattleTest(
            [Hit, NoCrit, MinDamage, Hit, HighProc],
            [new("Sleekcat", "Toxic Dust", "Flop")],
            [new("Blazehound", "Spin Kick") { Hp = 1 }, new("Shellkin", "Water Shot"), new("Drillhorn", "Tremor")]);

        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Toxic Dust"), P2(1)));
        t.ExpectedCreature(P2(1)).Status = Status.Poison;
        t.ExpectedLog.Add(new StatusEvent(P2(1), Status.Poison, StatusReason.None));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Spin Kick"), P1(1)));
        t.ExpectedLog.Add(new SuperEffectiveEvent(P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 127;
        t.ExpectedLog.Add(t.Damaged(P1(1)));
        t.ExpectedCreature(P2(1)).Hp = 0;
        t.ExpectedLog.Add(t.Damaged(P2(1), DamageReason.Poison));
        t.ExpectedLog.Add(new FaintEvent(P2(1), true));
        Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Pass, ChoiceType.Switch), t.Update(Choice.Move(1), Choice.Move(1)));

        // The flinch survives the pass (no move picked)...
        t.ExpectedLog.Add(t.Switched(P2(2)));
        t.ExpectedLog.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Pass, Choice.Switch(2)));
        Assert.True(t.Battle.GetSide(Player.P1).Active.Volatiles.Flinch);

        // ...but not picking a move.
        t.ExpectedLog.Add(t.Switched(P2(3)));
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        t.ExpectedLog.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        t.ExpectedLog.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Switch(3)));
        t.Verify();
    }
}
