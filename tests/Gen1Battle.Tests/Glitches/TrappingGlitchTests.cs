// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Cartridge glitches with Wrap and similar moves.</summary>
public class TrappingGlitchTests
{
    private static readonly Choice Forced = Choice.Move(0);

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Mirror Move + Wrap bug")]
    public void Mirror_Move_Wrap_bug()
    {
        const byte MIN_WRAP = 0;
        var t = new BattleTest(
            [MIN_WRAP, NoCrit, MinDamage, Miss, MIN_WRAP, NoCrit, MinDamage, Hit],
            [new("Stingjelly", "Coil", "Wave Crash")],
            [new("Crestwing", "Parrot", "Breeze")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Coil"), P2(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P1(1)));
        log.Add(new MoveEvent(P2(1), Move("Parrot"), P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Coil"), P1(1), Move("Parrot")));
        t.ExpectedCreature(P1(1)).Hp -= 20;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Choice[] expected = [Choice.Move(0)];
        Assert.Equal(expected, t.Choices(Player.P1));
        Assert.Equal(expected, t.Choices(Player.P2));
        log.Add(new CantEvent(P1(1), CantReason.Bound));
        log.Add(new MoveEvent(P2(1), Move("Coil"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 20;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(3));
        Choice choice = Choice.Move(0);
        Assert.Equal(BattleResult.Default, t.Update(choice, choice));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Wrap locking + KOs bug")]
    public void Wrap_locking_KOs_bug()
    {
        const byte PROC = 0;
        const byte MIN_WRAP = 0;
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, PROC, MIN_WRAP, NoCrit, MinDamage, Hit, Hit, NoCrit, MinDamage, Miss, NoCrit, MinDamage, Hit, PROC, NoCrit, MinDamage, Miss, MIN_WRAP, NoCrit, MinDamage, Hit, MIN_WRAP, NoCrit, MinDamage, Hit],
            [new("Serpentide", "Coil") { Hp = 21 }, new("Wyrmlord", "Wyrm Fury", "Cinder", "Coil")],
            [new("Stingdart", "Venom Jab") { Hp = 210 }, new("Cocoonsting", "Stiffen")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P2(1), Move("Venom Jab"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 20;
        log.Add(t.Damaged(P1(1)));
        t.ExpectedCreature(P1(1)).Status = Status.Poison;
        log.Add(new StatusEvent(P1(1), t.ExpectedCreature(P1(1)).Status, StatusReason.None));
        log.Add(new MoveEvent(P1(1), Move("Coil"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 17;
        log.Add(t.Damaged(P2(1)));
        t.ExpectedCreature(P1(1)).Hp = 0;
        log.Add(t.Damaged(P1(1), DamageReason.Poison));
        log.Add(new FaintEvent(P1(1), true));
        // Target should not still be bound after the user faints from residual damage
        Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Switch, ChoiceType.Pass), t.Update(Choice.Move(1), Choice.Move(1)));
        // (255/256) * (216/256) * (219/256) *  (221/256) * (1/39) ** 2 * (52/256)
        log.Add(t.Switched(P1(2)));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Pass));
        log.Add(new MoveEvent(P1(2), Move("Wyrm Fury"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 40;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Venom Jab"), P1(2)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P2(1)));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        log.Add(new MoveEvent(P1(2), Move("Cinder"), P2(1)));
        log.Add(new SuperEffectiveEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 91;
        log.Add(t.Damaged(P2(1)));
        t.ExpectedCreature(P2(1)).Status = Status.Burn;
        log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.None));
        log.Add(new MoveEvent(P2(1), Move("Venom Jab"), P1(2)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 20;
        log.Add(t.Damaged(P2(1), DamageReason.Burn));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        log.Add(new MoveEvent(P1(2), Move("Coil"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 23;
        log.Add(t.Damaged(P2(1)));
        log.Add(new CantEvent(P2(1), CantReason.Bound));
        t.ExpectedCreature(P2(1)).Hp = 0;
        log.Add(t.Damaged(P2(1), DamageReason.Burn));
        log.Add(new FaintEvent(P2(1), true));
        Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Pass, ChoiceType.Switch), t.Update(Choice.Move(3), Choice.Move(1)));
        log.Add(t.Switched(P2(2)));
        log.Add(new TurnEvent(5));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Pass, Choice.Switch(2)));
        // User should not still be locked into Wrap after residual KO
        Assert.Equal([Choice.Move(1), Choice.Move(2), Choice.Move(3)], t.Choices(Player.P1));
        log.Add(new MoveEvent(P1(2), Move("Coil"), P2(2)));
        t.ExpectedCreature(P2(2)).Hp -= 21;
        log.Add(t.Damaged(P2(2)));
        log.Add(new CantEvent(P2(2), CantReason.Bound));
        log.Add(new TurnEvent(6));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(3), Choice.Move(1)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Trapping sleep glitch")]
    public void Trapping_sleep_glitch()
    {
        // https://glitchcity.wiki/Trapping_move_and_sleep_glitch
        const byte MIN_WRAP = 0;
        const byte SLP_5 = 5;
        var t = new BattleTest(
            [MIN_WRAP, NoCrit, MinDamage, Hit, Hit, SLP_5],
            [new("Belljaw", "Coil", "Drowse Dust"), new("Droolbud", "Sip")],
            [new("Burrowpaw", "Scratchy", "Grit Throw"), new("Magnetling", "Zap", "Sonic Ping")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Coil"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 11;
        log.Add(t.Damaged(P2(1)));
        log.Add(new CantEvent(P2(1), CantReason.Bound));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Choice[] p1_choices = [Choice.Switch(2), Forced];
        Choice[] all_choices = [Choice.Switch(2), Choice.Move(1), Choice.Move(2)];
        Choice[] p2_choices = [Choice.Switch(2), Choice.Move(0)];
        Assert.Equal(p1_choices, t.Choices(Player.P1));
        Assert.Equal(p2_choices, t.Choices(Player.P2));
        log.Add(new MoveEvent(P1(1), Move("Coil"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 11;
        log.Add(t.Damaged(P2(1)));
        log.Add(new CantEvent(P2(1), CantReason.Bound));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Forced, Forced));
        Assert.Equal(all_choices, t.Choices(Player.P1));
        Assert.Equal(all_choices, t.Choices(Player.P2));
        log.Add(t.Switched(P2(2)));
        log.Add(new MoveEvent(P1(1), Move("Drowse Dust"), P2(2)));
        t.ExpectedCreature(P2(2)).Status = Status.Sleep(5);
        log.Add(new StatusEvent(P2(2), t.ExpectedCreature(P2(2)).Status, StatusReason.From, Move("Drowse Dust")));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Switch(2)));
        Assert.Equal(t.ExpectedCreature(P2(2)).Status, t.ActualAt(P2(1)).Status);
        Assert.Equal(all_choices, t.Choices(Player.P1));
        Assert.Equal(p2_choices, t.Choices(Player.P2));
        // Should not have a turn, can only pass!
        log.Add(new MoveEvent(P1(1), Move("Drowse Dust"), P2(2)));
        log.Add(new FailEvent(P2(2), FailReason.Sleep));
        log.Add(new TurnEvent(5));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Forced));
        // (191/256) * (6/7)
        Assert.Equal(t.ExpectedCreature(P2(2)).Status, t.ActualAt(P2(1)).Status);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Partial trapping move Mirror Move glitch")]
    public void Partial_trapping_move_Mirror_Move_glitch()
    {
        // https://glitchcity.wiki/Partial_trapping_move_Mirror_Move_link_battle_glitch
        // https://pkmn.cc/bulba-glitch-1#Mirror_Move_glitch
        const byte MIN_WRAP = 0;
        var t = new BattleTest(
            [MIN_WRAP, NoCrit, MaxDamage, Miss, MIN_WRAP, NoCrit, MaxDamage, Hit, MIN_WRAP, NoCrit, MaxDamage, Hit],
            [new("Crestwing", "Quickstep", "Parrot")],
            [new("Flamewing", "Glower", "Flame Ring"), new("Dozetapir", "Thump")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Quickstep"), P1(1)));
        log.Add(new BoostEvent(P1(1), BoostReason.Speed, 2));
        log.Add(new MoveEvent(P2(1), Move("Flame Ring"), P1(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P2(1)));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        log.Add(new MoveEvent(P1(1), Move("Parrot"), P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Flame Ring"), P2(1), Move("Parrot")));
        log.Add(new ResistedEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 5;
        log.Add(t.Damaged(P2(1)));
        log.Add(new CantEvent(P2(1), CantReason.Bound));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        log.Add(new FatalGlitchEvent(P1(1), FatalGlitch.MirrorMoveDesync));
        log.Add(t.Switched(P2(2)));
        log.Add(new MoveEvent(P1(1), Move("Flame Ring"), P2(2)));
        t.ExpectedCreature(P2(2)).Hp -= 12;
        log.Add(t.Damaged(P2(2)));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(0), Choice.Switch(2)));
        t.Verify();
    }
}
