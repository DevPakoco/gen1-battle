// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Cartridge glitches with Mimic, Metronome, Mirror Move and Transform.</summary>
public class CopyMoveGlitchTests
{
    private static readonly Choice Forced = Choice.Move(0);

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Disable + Transform bug")]
    public void Disable_Transform_bug()
    {
        const byte DISABLE_MOVE_2 = 1;
        const byte DISABLE_DURATION_5 = 4;
        {
            var t = new BattleTest(
                [Hit, DISABLE_MOVE_2, DISABLE_DURATION_5],
                [new("Orbling", "Lockdown", "Flop")],
                [new("Hornfin", "Morph", "Water Shot", "Flop", "Fog")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Lockdown"), P2(1)));
            log.Add(new StartEvent(P2(1), StartReason.Disable, Move("Water Shot")));
            log.Add(new MoveEvent(P2(1), Move("Morph"), P1(1)));
            log.Add(new TransformEvent(P2(1), P1(1)));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            // BUG: Pokémon Showdown saves move identity instead of slot
            // try expectEqualSlices(Choice, &[_]Choice{move(1), move(2)}, choices[0..n]);
            Assert.Equal([Choice.Move(1)], t.Choices(Player.P2));
            t.Verify();
        }
        {
            var t = new BattleTest(
                [Hit, DISABLE_MOVE_2, DISABLE_DURATION_5],
                [new("Orbling", "Lockdown", "Water Shot", "Flop")],
                [new("Hornfin", "Morph", "Flop", "Water Shot", "Fog")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Lockdown"), P2(1)));
            log.Add(new StartEvent(P2(1), StartReason.Disable, Move("Flop")));
            log.Add(new MoveEvent(P2(1), Move("Morph"), P1(1)));
            log.Add(new TransformEvent(P2(1), P1(1)));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            // BUG: Pokémon Showdown saves move identity instead of slot
            // try expectEqualSlices(Choice, &[_]Choice{move(1), move(2)}, choices[0..n]);
            Assert.Equal([Choice.Move(1), Choice.Move(3)], t.Choices(Player.P2));
            t.Verify();
        }
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Infinite Metronome")]
    public void Infinite_Metronome()
    {
        byte skull_bash = Move("Head Ram");
        byte mirror_move = Move("Parrot");
        byte fly = Move("Soar");
        byte pound = Move("Thump");
        // Charge
        {
            var t = new BattleTest(
                [skull_bash, mirror_move, mirror_move, fly, NoCrit, MinDamage, NoCrit, MinDamage, Miss],
                [new("Moonpip", "Wag Finger")],
                [new("Moonbell", "Wag Finger")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P2(1), Move("Wag Finger"), P2(1)));
            log.Add(new MoveEvent(P2(1), Move("Head Ram"), default, Move("Wag Finger")));
            log.Add(new LastStillEvent());
            log.Add(new PrepareEvent(P2(1), Move("Head Ram")));
            log.Add(new MoveEvent(P1(1), Move("Wag Finger"), P1(1)));
            log.Add(new MoveEvent(P1(1), Move("Parrot"), P1(1), Move("Wag Finger")));
            log.Add(new MoveEvent(P1(1), Move("Wag Finger"), P1(1), Move("Parrot")));
            log.Add(new MoveEvent(P1(1), Move("Parrot"), P1(1), Move("Wag Finger")));
            log.Add(new MoveEvent(P1(1), Move("Wag Finger"), P1(1), Move("Parrot")));
            log.Add(new MoveEvent(P1(1), Move("Soar"), default, Move("Wag Finger")));
            log.Add(new LastStillEvent());
            log.Add(new PrepareEvent(P1(1), Move("Soar")));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(16, t.Active(Player.P1).Moves[0].PP);
            Assert.Equal(16, t.Active(Player.P1).Moves[0].PP);
            log.Add(new MoveEvent(P2(1), Move("Head Ram"), P1(1)));
            log.Add(new LastMissEvent());
            log.Add(new MissEvent(P2(1)));
            log.Add(new MoveEvent(P1(1), Move("Soar"), P2(1)));
            log.Add(new LastMissEvent());
            log.Add(new MissEvent(P1(1)));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Forced, Forced));
            Assert.Equal(15, t.Active(Player.P1).Moves[0].PP);
            Assert.Equal(15, t.Active(Player.P1).Moves[0].PP);
            t.Verify();
        }
        // non-Charge
        {
            var t = new BattleTest(
                [pound, NoCrit, MinDamage, Hit, mirror_move, NoCrit, MinDamage, Hit],
                [new("Moonpip", "Wag Finger")],
                [new("Moonbell", "Wag Finger")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P2(1), Move("Wag Finger"), P2(1)));
            log.Add(new MoveEvent(P2(1), Move("Thump"), P1(1), Move("Wag Finger")));
            t.ExpectedCreature(P1(1)).Hp -= 54;
            log.Add(t.Damaged(P1(1)));
            log.Add(new MoveEvent(P1(1), Move("Wag Finger"), P1(1)));
            log.Add(new MoveEvent(P1(1), Move("Parrot"), P1(1), Move("Wag Finger")));
            log.Add(new MoveEvent(P1(1), Move("Thump"), P2(1), Move("Parrot")));
            t.ExpectedCreature(P2(1)).Hp -= 34;
            log.Add(t.Damaged(P2(1)));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            // (1/163) ** 2 * (255/256) ** 2 * (226/256) * (239/256) * (1/39) ** 2
            t.Verify();
        }
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Mirror Move/Metronome + Substitute bug")]
    public void Mirror_Move_Metronome_Substitute_bug()
    {
        byte seismic_toss = Move("Body Toss");
        byte bonemerang = Move("Bone Loop");
        var t = new BattleTest(
            [seismic_toss, Hit, NoCrit, MinDamage, Miss, bonemerang, NoCrit, MinDamage, Hit],
            [new("Jabfist", "Wag Finger")],
            [new("Spoonling", "Decoy", "Ooze Bomb")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Substitute));
        t.ExpectedCreature(P2(1)).Hp -= 70;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P1(1), Move("Wag Finger"), P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Body Toss"), P2(1), Move("Wag Finger")));
        log.Add(new EndEvent(P2(1), EndReason.Substitute));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        log.Add(new MoveEvent(P2(1), Move("Ooze Bomb"), P1(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P2(1)));
        log.Add(new MoveEvent(P1(1), Move("Wag Finger"), P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Bone Loop"), P2(1), Move("Wag Finger")));
        t.ExpectedCreature(P2(1)).Hp -= 71;
        log.Add(t.Damaged(P2(1)));
        // BUG: Pokémon Showdown's broken useMove mechanics mean subFainted never gets cleared
        t.ExpectedCreature(P2(1)).Hp -= 71;
        log.Add(t.Damaged(P2(1)));
        log.Add(new HitCountEvent(P2(1), 2));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        //  (1/163) * (1/256) * (229/256) * (218/256) * (1/39)
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Mimic infinite PP bug")]
    public void Mimic_infinite_PP_bug()
    {
        // Mimic first
        {
            byte[] rolls = [Hit, 1, .. Enumerable.Repeat(new[] { NoCrit, Hit }, 15).SelectMany(x => x)];
            var t = new BattleTest(
                rolls,
                [new("Shadowgas", "Flop", "Big Kick")],
                [new("Shadowgas", "Echo Move", "Big Kick", "Flop") { Level = 99 }, new("Moonbell", "Flop")]);
            Assert.Equal(BattleResult.Default, t.Battle.Update(Choice.Pass, Choice.Pass));
            Assert.Equal(BattleResult.Default, t.Battle.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(15, t.Active(Player.P2).Moves[0].PP);
            Assert.Equal(15, t.ActualAt(P2(1)).Moves[0].PP);
            Assert.Equal(8, t.Active(Player.P2).Moves[1].PP);
            Assert.Equal(8, t.ActualAt(P2(1)).Moves[1].PP);
            // BUG: can't implement Pokémon Showdown's negative PP so need to stop iterating early
            for (int i = 0; i < 15; i++)
            {
                Assert.Equal(BattleResult.Default, t.Battle.Update(Choice.Move(1), Choice.Move(1)));
            }
            Assert.Equal(0, t.Active(Player.P2).Moves[0].PP);
            Assert.Equal(0, t.ActualAt(P2(1)).Moves[0].PP);
            Assert.Equal(8, t.Active(Player.P2).Moves[1].PP);
            Assert.Equal(8, t.ActualAt(P2(1)).Moves[1].PP);
            Assert.Equal(BattleResult.Default, t.Battle.Update(Choice.Move(1), Choice.Switch(2)));
            Assert.Equal(0, t.ActualAt(P2(2)).Moves[0].PP);
            Assert.Equal(8, t.ActualAt(P2(2)).Moves[1].PP);
            t.Random.AssertExhausted();
        }
        // Mimicked move first
        {
            byte[] rolls = [Hit, 1, .. Enumerable.Repeat(new[] { NoCrit, Hit }, 15).SelectMany(x => x)];
            var t = new BattleTest(
                rolls,
                [new("Shadowgas", "Flop", "Big Kick")],
                [new("Shadowgas", "Big Kick", "Echo Move", "Flop") { Level = 99 }, new("Moonbell", "Flop")]);
            Assert.Equal(BattleResult.Default, t.Battle.Update(Choice.Pass, Choice.Pass));
            Assert.Equal(BattleResult.Default, t.Battle.Update(Choice.Move(1), Choice.Move(2)));
            Assert.Equal(8, t.Active(Player.P2).Moves[0].PP);
            Assert.Equal(8, t.ActualAt(P2(1)).Moves[0].PP);
            Assert.Equal(15, t.Active(Player.P2).Moves[1].PP);
            Assert.Equal(15, t.ActualAt(P2(1)).Moves[1].PP);
            // BUG: can't implement Pokémon Showdown's negative PP so need to stop iterating early
            for (int i = 0; i < 15; i++)
            {
                Assert.Equal(BattleResult.Default, t.Battle.Update(Choice.Move(1), Choice.Move(2)));
            }
            // BUG: Pokémon Showdown decrements the wrong slot here
            Assert.Equal(8, t.Active(Player.P2).Moves[0].PP);
            Assert.Equal(8, t.ActualAt(P2(1)).Moves[0].PP);
            Assert.Equal(0, t.Active(Player.P2).Moves[1].PP);
            Assert.Equal(0, t.ActualAt(P2(1)).Moves[1].PP);
            Assert.Equal(BattleResult.Default, t.Battle.Update(Choice.Move(1), Choice.Switch(2)));
            Assert.Equal(8, t.ActualAt(P2(2)).Moves[0].PP);
            Assert.Equal(0, t.ActualAt(P2(2)).Moves[1].PP);
            t.Random.AssertExhausted();
        }
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Transform + Mirror Move/Metronome PP error")]
    public void Transform_Mirror_Move_Metronome_PP_error()
    {
        // https://pkmn.cc/bulba/Transform_glitches#Transform_.2B_Mirror_Move.2FMetronome_PP_error
        // https://www.youtube.com/watch?v=_c7tQkSyz7E
        const byte TIE_1 = 0;
        const byte TIE_2 = 255;
        // PP
        {
            var t = new BattleTest(
                [Hit, TIE_2, Hit, Hit],
                [new("Wishkit", "Morph", "Frost Ray", "Mind Crush")],
                [new("Sparrowpeck", "Snarl", "Glower", "Parrot")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Morph"), P2(1)));
            log.Add(new TransformEvent(P1(1), P2(1)));
            log.Add(new MoveEvent(P2(1), Move("Snarl"), P1(1)));
            log.Add(new BoostEvent(P1(1), BoostReason.Attack, -1));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(16, t.ActualAt(P1(1)).Moves[2].PP);
            log.Add(new MoveEvent(P2(1), Move("Snarl"), P1(1)));
            log.Add(new BoostEvent(P1(1), BoostReason.Attack, -1));
            log.Add(new MoveEvent(P1(1), Move("Parrot"), P1(1)));
            log.Add(new MoveEvent(P1(1), Move("Snarl"), P2(1), Move("Parrot")));
            log.Add(new BoostEvent(P2(1), BoostReason.Attack, -1));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(3), Choice.Move(1)));
            Assert.Equal(17, t.ActualAt(P1(1)).Moves[2].PP);
            t.Verify();
        }
        // Struggle softlock
        {
            var t = new BattleTest(
                [Hit, TIE_1, Hit, Hit, Hit, NoCrit, MinDamage, Miss, NoCrit, MinDamage, Miss, Miss],
                [new("Blobcopy", "Morph") { Level = 34 }, new("Smogball", "Big Bang")],
                [new("Sparrowpeck", "Snarl", "Glower", "Parrot") { Level = 23 }]);
            var log = t.ExpectedLog;
            t.ActualAt(P1(1)).Moves[0].PP = 1;
            t.Start();
            Assert.Equal([Choice.Switch(2), Choice.Move(1)], t.Choices(Player.P1));
            log.Add(new MoveEvent(P1(1), Move("Morph"), P2(1)));
            log.Add(new TransformEvent(P1(1), P2(1)));
            log.Add(new MoveEvent(P2(1), Move("Snarl"), P1(1)));
            log.Add(new BoostEvent(P1(1), BoostReason.Attack, -1));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            log.Add(new MoveEvent(P1(1), Move("Parrot"), P1(1)));
            log.Add(new MoveEvent(P1(1), Move("Snarl"), P2(1), Move("Parrot")));
            log.Add(new BoostEvent(P2(1), BoostReason.Attack, -1));
            log.Add(new MoveEvent(P2(1), Move("Snarl"), P1(1)));
            log.Add(new BoostEvent(P1(1), BoostReason.Attack, -1));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(3), Choice.Move(1)));
            log.Add(t.Switched(P1(2)));
            log.Add(new MoveEvent(P2(1), Move("Snarl"), P1(2)));
            log.Add(new BoostEvent(P1(2), BoostReason.Attack, -1));
            log.Add(new TurnEvent(4));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Move(1)));
            log.Add(new MoveEvent(P1(2), Move("Big Bang"), P2(1)));
            log.Add(new LastMissEvent());
            log.Add(new MissEvent(P1(2)));
            t.ExpectedCreature(P1(2)).Hp = 0;
            log.Add(new FaintEvent(P1(2), true));
            Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Switch, ChoiceType.Pass), t.Update(Choice.Move(1), Choice.Move(1)));
            log.Add(t.Switched(P1(1)));
            log.Add(new TurnEvent(5));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Pass));
            Assert.Equal([Choice.Move(0)], t.Choices(Player.P1));
            log.Add(new FatalGlitchEvent(P1(1), FatalGlitch.StruggleFreeze));
            log.Add(new MoveEvent(P1(1), Move("Strain"), P2(1)));
            log.Add(new LastMissEvent());
            log.Add(new MissEvent(P1(1)));
            log.Add(new MoveEvent(P2(1), Move("Snarl"), P1(1)));
            log.Add(new LastMissEvent());
            log.Add(new MissEvent(P2(1)));
            log.Add(new TurnEvent(6));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(0), Choice.Move(1)));
            t.Verify();
        }
        // Disable softlock
        {
            var t = new BattleTest(
                [Hit, TIE_1, Hit, Hit, Hit],
                [new("Blobcopy", "Morph") { Level = 34 }, new("Smogball", "Big Bang")],
                [new("Sparrowpeck", "Snarl", "Glower", "Parrot") { Level = 23 }, new("Dozetapir", "Lockdown") { Level = 23 }]);
            var log = t.ExpectedLog;
            t.ActualAt(P1(1)).Moves[0].PP = 1;
            t.Start();
            log.Add(new MoveEvent(P1(1), Move("Morph"), P2(1)));
            log.Add(new TransformEvent(P1(1), P2(1)));
            log.Add(new MoveEvent(P2(1), Move("Snarl"), P1(1)));
            log.Add(new BoostEvent(P1(1), BoostReason.Attack, -1));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            log.Add(new MoveEvent(P1(1), Move("Parrot"), P1(1)));
            log.Add(new MoveEvent(P1(1), Move("Snarl"), P2(1), Move("Parrot")));
            log.Add(new BoostEvent(P2(1), BoostReason.Attack, -1));
            log.Add(new MoveEvent(P2(1), Move("Snarl"), P1(1)));
            log.Add(new BoostEvent(P1(1), BoostReason.Attack, -1));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(3), Choice.Move(1)));
            log.Add(t.Switched(P1(2)));
            log.Add(t.Switched(P2(2)));
            log.Add(new TurnEvent(4));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Switch(2)));
            log.Add(t.Switched(P1(1)));
            log.Add(new MoveEvent(P2(2), Move("Lockdown"), P1(1)));
            log.Add(new FatalGlitchEvent(P2(2), FatalGlitch.DisableFreeze));
            log.Add(new FailEvent(P1(1), FailReason.None));
            log.Add(new TurnEvent(5));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Move(1)));
            t.Verify();
        }
    }
}
