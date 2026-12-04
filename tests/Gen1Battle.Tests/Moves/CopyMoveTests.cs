// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Data;
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Moves that copy or call others.</summary>
public class CopyMoveTests
{
    private static readonly Choice Forced = Choice.Move(0);

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Mimic effect")]
    public void Mimic_effect()
    {
        // While the user remains active, this move is replaced by a random move known by the target,
        // even if the user already knows that move. The copied move keeps the remaining PP for this
        // move, regardless of the copied move's maximum PP. Whenever one PP is used for a copied move,
        // one PP is used for this move.
        var t = new BattleTest(
            [Hit, 2],
            [new("Mimewall", "Echo Move"), new("Psyling", "Flop")],
            [new("Balloonpuff", "Snowstorm", "Thunder Strike", "Flop")]);
        var log = t.ExpectedLog;
        int pp = t.ExpectedCreature(P1(1)).Moves[0].PP;
        Assert.Equal(Move("Echo Move"), t.ActualCreature(P1(1)).Moves[0].Id);
        Assert.Equal(pp, t.ActualCreature(P1(1)).Moves[0].PP);
        log.Add(new MoveEvent(P1(1), Move("Echo Move"), P2(1)));
        log.Add(new StartEvent(P1(1), StartReason.Mimic, Move("Flop")));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(3)));
        Assert.Equal(Move("Flop"), t.Active(Player.P1).Moves[0].Id);
        Assert.Equal(pp - 1, t.Active(Player.P1).Moves[0].PP);
        log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(3)));
        Assert.Equal(Move("Flop"), t.Active(Player.P1).Moves[0].Id);
        Assert.Equal(pp - 2, t.Active(Player.P1).Moves[0].PP);
        log.Add(t.Switched(P1(2)));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Move(3)));
        log.Add(t.Switched(P1(1)));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new TurnEvent(5));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Move(3)));
        Assert.Equal(Move("Echo Move"), t.Active(Player.P1).Moves[0].Id);
        Assert.Equal(pp - 2, t.Active(Player.P1).Moves[0].PP);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Metronome effect")]
    public void Metronome_effect()
    {
        // A random move is selected for use, other than Metronome or Struggle.
        const byte MIN_WRAP = 0;
        const byte THRASH_3 = 0;
        const byte CFZ_2 = 0;
        const byte CFZ_CAN = 0;
        const byte MIMIC_2 = 1;
        const byte DISABLE_MOVE_2 = 1;
        const byte DISABLE_DURATION_3 = 2;
        byte wrap = Move("Coil");
        byte petal_dance = Move("Petal Storm");
        byte mimic = Move("Echo Move");
        byte disable = Move("Lockdown");
        byte rage = Move("Fume");
        byte quick_attack = Move("Quick Jab");
        var t = new BattleTest(
            [wrap, MIN_WRAP, NoCrit, MinDamage, Hit, petal_dance, THRASH_3, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Miss, CFZ_2, NoCrit, MinDamage, Miss, CFZ_CAN, mimic, Hit, MIMIC_2, disable, Hit, DISABLE_MOVE_2, DISABLE_DURATION_3, rage, NoCrit, MinDamage, Hit],
            [new("Moonbell", "Wag Finger", "Flop")],
            [new("Rageape", "Wag Finger", "Echo Move", "Claw Flurry")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P2(1), Move("Wag Finger"), P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Coil"), P1(1), Move("Wag Finger")));
        t.ExpectedCreature(P1(1)).Hp -= 14;
        log.Add(t.Damaged(P1(1)));
        log.Add(new CantEvent(P1(1), CantReason.Bound));
        log.Add(new TurnEvent(2));
        // Pokémon Showdown partial trapping lock doesn't work with Metronome...
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal([Forced], t.Choices(Player.P2));
        log.Add(new MoveEvent(P2(1), Move("Coil"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 14;
        log.Add(t.Damaged(P1(1)));
        log.Add(new CantEvent(P1(1), CantReason.Bound));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Forced, Forced));
        log.Add(new MoveEvent(P2(1), Move("Wag Finger"), P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Petal Storm"), P1(1), Move("Wag Finger")));
        t.ExpectedCreature(P1(1)).Hp -= 41;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        Assert.Equal([Forced], t.Choices(Player.P2));
        log.Add(new MoveEvent(P2(1), Move("Petal Storm"), P1(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P2(1)));
        log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        log.Add(new TurnEvent(5));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Forced));
        log.Add(new MoveEvent(P2(1), Move("Petal Storm"), P1(1)));
        log.Add(new StartEvent(P2(1), StartReason.ConfusionSilent));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P2(1)));
        log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        log.Add(new TurnEvent(6));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Forced));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Confusion));
        log.Add(new MoveEvent(P2(1), Move("Wag Finger"), P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Echo Move"), P1(1), Move("Wag Finger")));
        log.Add(new StartEvent(P2(1), StartReason.Mimic, Move("Flop")));
        log.Add(new MoveEvent(P1(1), Move("Wag Finger"), P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Lockdown"), P2(1), Move("Wag Finger")));
        byte disabled = Move("Echo Move");
        log.Add(new StartEvent(P2(1), StartReason.Disable, disabled));
        log.Add(new TurnEvent(7));
        // Metronome -> Mimic only works on Pokémon Showdown if Mimic
        // is in the moveset and replaces *that* slot instead of Metronome
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        // (1/2) ** 2 * (1/163) ** 2 * (255/256) * (140/256) * (1/3)
        Assert.Equal([Choice.Move(1), Choice.Move(3)], t.Choices(Player.P2));
        log.Add(new EndEvent(P2(1), EndReason.Confusion));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new MoveEvent(P1(1), Move("Wag Finger"), P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Fume"), P2(1), Move("Wag Finger")));
        t.ExpectedCreature(P2(1)).Hp -= 25;
        log.Add(t.Damaged(P2(1)));
        log.Add(new TurnEvent(8));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        // (7/8) * (1/4) * (1/163) * (255/256) * (226/256) * (1/39)
        Assert.Equal([Forced], t.Choices(Player.P1));
        Assert.Equal([Choice.Move(1), Choice.Move(3)], t.Choices(Player.P2));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: MirrorMove effect")]
    public void MirrorMove_effect()
    {
        // The user uses the last move used by the target. Fails if the target has not made a move, or
        // if the last move used was Mirror Move.
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, NoCrit, MinDamage, NoCrit, MinDamage, NoCrit, MinDamage, NoCrit, MinDamage, NoCrit, MinDamage, Miss, NoCrit, MinDamage, NoCrit, MinDamage, Miss],
            [new("Hookbeak", "Parrot", "Beak Jab", "Soar")],
            [new("Crestwing", "Parrot", "Star Shot"), new("Finchhawk", "Breeze")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Parrot"), P1(1)));
        log.Add(new FailEvent(P1(1), FailReason.None));
        log.Add(new MoveEvent(P2(1), Move("Parrot"), P2(1)));
        log.Add(new FailEvent(P2(1), FailReason.None));
        log.Add(new TurnEvent(2));
        // Can't Mirror Move if no move has been used or if Mirror Move is last used
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(Move("Parrot"), t.Battle.GetSide(Player.P1).LastUsedMove);
        Assert.Equal(Move("Parrot"), t.Battle.GetSide(Player.P2).LastUsedMove);
        Assert.Equal(31, t.ActualCreature(P1(1)).Moves[0].PP);
        Assert.Equal(31, t.ActualCreature(P2(1)).Moves[0].PP);
        log.Add(new MoveEvent(P1(1), Move("Beak Jab"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 43;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Parrot"), P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Beak Jab"), P1(1), Move("Parrot")));
        t.ExpectedCreature(P1(1)).Hp -= 44;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(3));
        // Can Mirror Move regular attacks
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        // (255/256) ** 2 * (206/256) * (211/256) * (1/39) ** 2
        Assert.Equal(Move("Beak Jab"), t.Battle.GetSide(Player.P1).LastUsedMove);
        Assert.Equal(Move("Beak Jab"), t.Battle.GetSide(Player.P2).LastUsedMove);
        Assert.Equal(31, t.ActualCreature(P1(1)).Moves[0].PP);
        Assert.Equal(30, t.ActualCreature(P2(1)).Moves[0].PP);
        log.Add(new MoveEvent(P1(1), Move("Parrot"), P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Beak Jab"), P2(1), Move("Parrot")));
        t.ExpectedCreature(P2(1)).Hp -= 43;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Star Shot"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 74;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        // (255/256) * (206/256) * (211/256) * (1/39) ** 2
        Assert.Equal(Move("Beak Jab"), t.Battle.GetSide(Player.P1).LastUsedMove);
        Assert.Equal(Move("Star Shot"), t.Battle.GetSide(Player.P2).LastUsedMove);
        Assert.Equal(30, t.ActualCreature(P1(1)).Moves[0].PP);
        Assert.Equal(30, t.ActualCreature(P2(1)).Moves[0].PP);
        log.Add(new MoveEvent(P1(1), Move("Parrot"), P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Star Shot"), P2(1), Move("Parrot")));
        t.ExpectedCreature(P2(1)).Hp -= 74;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Parrot"), P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Star Shot"), P1(1), Move("Parrot")));
        t.ExpectedCreature(P1(1)).Hp -= 74;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(5));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(Move("Star Shot"), t.Battle.GetSide(Player.P1).LastUsedMove);
        Assert.Equal(Move("Star Shot"), t.Battle.GetSide(Player.P2).LastUsedMove);
        Assert.Equal(29, t.ActualCreature(P1(1)).Moves[0].PP);
        Assert.Equal(29, t.ActualCreature(P2(1)).Moves[0].PP);
        log.Add(new MoveEvent(P1(1), Move("Soar"), default));
        log.Add(new LastStillEvent());
        log.Add(new PrepareEvent(P1(1), Move("Soar")));
        log.Add(new MoveEvent(P2(1), Move("Parrot"), P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Star Shot"), P1(1), Move("Parrot")));
        t.ExpectedCreature(P1(1)).Hp -= 74;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(6));
        // Should actually copy Swift and not Fly
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(3), Choice.Move(1)));
        Assert.Equal(Move("Star Shot"), t.Battle.GetSide(Player.P1).LastUsedMove);
        Assert.Equal(Move("Star Shot"), t.Battle.GetSide(Player.P2).LastUsedMove);
        Assert.Equal(29, t.ActualCreature(P1(1)).Moves[0].PP);
        Assert.Equal(28, t.ActualCreature(P2(1)).Moves[0].PP);
        log.Add(new MoveEvent(P1(1), Move("Soar"), P2(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P1(1)));
        log.Add(new MoveEvent(P2(1), Move("Parrot"), P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Soar"), default, Move("Parrot")));
        log.Add(new LastStillEvent());
        log.Add(new PrepareEvent(P2(1), Move("Soar")));
        log.Add(new TurnEvent(7));
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(1)));
        Assert.Equal(Move("Soar"), t.Battle.GetSide(Player.P1).LastUsedMove);
        Assert.Equal(Move("Parrot"), t.Battle.GetSide(Player.P2).LastUsedMove);
        Assert.Equal(29, t.ActualCreature(P1(1)).Moves[0].PP);
        Assert.Equal(28, t.ActualCreature(P2(1)).Moves[0].PP);
        log.Add(new MoveEvent(P1(1), Move("Beak Jab"), P2(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P1(1)));
        log.Add(new MoveEvent(P2(1), Move("Soar"), P1(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P2(1)));
        log.Add(new TurnEvent(8));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Forced));
        Assert.Equal(29, t.ActualCreature(P1(1)).Moves[0].PP);
        Assert.Equal(27, t.ActualCreature(P2(1)).Moves[0].PP);
        log.Add(t.Switched(P2(2)));
        log.Add(new MoveEvent(P1(1), Move("Parrot"), P1(1)));
        log.Add(new FailEvent(P1(1), FailReason.None));
        log.Add(new TurnEvent(9));
        // Switching resets last used moves
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Switch(2)));
        Assert.Equal(Move("Parrot"), t.Battle.GetSide(Player.P1).LastUsedMove);
        Assert.Equal(0, t.Battle.GetSide(Player.P2).LastUsedMove);
        Assert.Equal(28, t.ActualCreature(P1(1)).Moves[0].PP);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Transform effect")]
    public void Transform_effect()
    {
        // The user transforms into the target. The target's current stats, stat stages, types, moves,
        // DVs, species, and sprite are copied. The user's level and HP remain the same and each copied
        // move receives only 5 PP. This move can hit a target using Dig or Fly.
        const byte TIE_1 = 0;
        const byte TIE_2 = 255;
        const byte no_crit = 6;
        var t = new BattleTest(
            [TIE_1, NoCrit, MinDamage, NoCrit, MinDamage, Miss, TIE_2, no_crit, MinDamage, Hit, no_crit, MinDamage, Hit, TIE_2],
            [new("Wishkit", "Blade Dance", "Morph") { Level = 50 }, new("Blobcopy", "Morph") { Dvs = new DVs(0, 0, 0, 0) }],
            [new("Frostwing", "Quickstep", "Soar", "Beak Jab")]);
        var log = t.ExpectedLog;
        int pp = t.ExpectedCreature(P1(1)).Moves[1].PP;
        log.Add(new MoveEvent(P2(1), Move("Quickstep"), P2(1)));
        log.Add(new BoostEvent(P2(1), BoostReason.Speed, 2));
        log.Add(new MoveEvent(P1(1), Move("Blade Dance"), P1(1)));
        log.Add(new BoostEvent(P1(1), BoostReason.Attack, 2));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(2, t.Active(Player.P1).Boosts.Attack);
        Assert.Equal(2, t.Active(Player.P2).Boosts.Speed);
        log.Add(new MoveEvent(P2(1), Move("Soar"), default));
        log.Add(new LastStillEvent());
        log.Add(new PrepareEvent(P2(1), Move("Soar")));
        log.Add(new MoveEvent(P1(1), Move("Morph"), P2(1)));
        log.Add(new TransformEvent(P1(1), P2(1)));
        log.Add(new TurnEvent(3));
        // Transform can hit an invulnerable target
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        // Transform should copy species, types, stats, and boosts but not level or HP
        Assert.Equal(pp - 1, t.ActualCreature(P1(1)).Moves[1].PP);
        Assert.Equal(BattleTest.Data.GetSpecies("Frostwing"), t.Active(Player.P1).Species);
        Assert.Equal((t.Active(Player.P2).Type1, t.Active(Player.P2).Type2), (t.Active(Player.P1).Type1, t.Active(Player.P1).Type2));
        Assert.Equal(50, t.ActualCreature(P1(1)).Level);
        Assert.Equal(t.Active(Player.P2).Stats with { Hp = 0 }, t.Active(Player.P1).Stats with { Hp = 0 });
        Assert.Equal(t.Active(Player.P2).Boosts, t.Active(Player.P1).Boosts);
        Assert.Equal([new MoveSlot(Move("Quickstep"), 5), new MoveSlot(Move("Soar"), 5), new MoveSlot(Move("Beak Jab"), 5), default], t.Active(Player.P1).Moves);
        log.Add(new MoveEvent(P1(1), Move("Beak Jab"), P2(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P1(1)));
        log.Add(new MoveEvent(P2(1), Move("Soar"), P1(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P2(1)));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(3), Forced));
        log.Add(new MoveEvent(P2(1), Move("Beak Jab"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 35;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Beak Jab"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 18;
        log.Add(t.Damaged(P2(1)));
        log.Add(new TurnEvent(5));
        // pkmn: a transformed Pokémon keeps its original crit rate, so this roll is a crit there. The
        // cartridge reads the species Transform overwrote (see docs/mechanics.md): no crit,
        // and the damage uses the transformed stats. The speeds tie.
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(3), Choice.Move(3)));
        // (1/2) * (255/256) ** 2 * (214/256) * (50/256) * (1/39) ** 2
        log.Add(new MoveEvent(P2(1), Move("Quickstep"), P2(1)));
        log.Add(new BoostEvent(P2(1), BoostReason.Speed, 2));
        log.Add(new MoveEvent(P1(1), Move("Quickstep"), P1(1)));
        log.Add(new BoostEvent(P1(1), BoostReason.Speed, 2));
        log.Add(new TurnEvent(6));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(t.Active(Player.P2).Stats with { Hp = 0 }, t.Active(Player.P1).Stats with { Hp = 0 });
        Assert.Equal(t.Active(Player.P2).Boosts, t.Active(Player.P1).Boosts);
        log.Add(t.Switched(P1(2)));
        log.Add(new MoveEvent(P2(1), Move("Quickstep"), P2(1)));
        log.Add(new BoostEvent(P2(1), BoostReason.Speed, 2));
        log.Add(new TurnEvent(7));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Move(1)));
        Assert.Equal(BattleTest.Data.GetSpecies("Wishkit"), t.ActualAt(P1(2)).Species);
        Assert.Equal(pp - 1, t.ActualAt(P1(2)).Moves[1].PP);
        var stats = t.ActualAt(P1(1)).Stats;
        Assert.Equal(stats, t.Active(Player.P1).Stats);
        log.Add(new MoveEvent(P2(1), Move("Quickstep"), P2(1)));
        log.Add(new FailEvent(P2(1), FailReason.None));
        log.Add(new MoveEvent(P1(2), Move("Morph"), P2(1)));
        log.Add(new TransformEvent(P1(2), P2(1)));
        log.Add(new TurnEvent(8));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(t.Active(Player.P2).Stats with { Hp = 0 }, t.Active(Player.P1).Stats with { Hp = 0 });
        log.Add(t.Switched(P1(1)));
        log.Add(new MoveEvent(P2(1), Move("Quickstep"), P2(1)));
        log.Add(new FailEvent(P2(1), FailReason.None));
        log.Add(new TurnEvent(9));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Move(1)));
        Assert.Equal(stats, t.ActualAt(P1(2)).Stats);
        t.Verify();
    }
}
