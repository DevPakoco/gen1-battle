// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Random;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Which choices a player has.</summary>
public class ChoiceTests
{
    [Fact]
    [Source("core.asm:MoveSelectionMenu")]
    public void Lists_switches_then_moves_with_PP()
    {
        var t = new BattleTest(
            [new("Sparkmouse", "Bump", "Zap", "Flop") { PP = [5, 0, 5] }, new("Leafling", "Bump"), new("Emberpup", "Bump") { Hp = 0 }],
            [new("Shellkin", "Bump")]);
        t.Start();

        Assert.Equal(
            new[] { Choice.Switch(2), Choice.Move(1), Choice.Move(3) },
            t.Choices(Player.P1, ChoiceType.Move));
        Assert.Equal(new[] { Choice.Switch(2) }, t.Choices(Player.P1, ChoiceType.Switch));
        Assert.Equal(new[] { Choice.Pass }, t.Choices(Player.P2, ChoiceType.Switch));
        Assert.Equal(new[] { Choice.Pass }, t.Choices(Player.P2, ChoiceType.Pass));
    }

    [Fact]
    [Source("core.asm:AnyMoveToSelect")]
    public void Offers_Struggle_when_no_move_has_PP()
    {
        var t = new BattleTest([new("Sparkmouse", "Bump", "Zap") { PP = [0, 0] }], [new("Shellkin", "Bump")]);
        t.Start();
        Assert.Equal(new[] { Choice.Move(0) }, t.Choices(Player.P1, ChoiceType.Move));
    }

    [Fact]
    public void Rejects_choices_that_are_not_legal()
    {
        var t = new BattleTest([new("Sparkmouse", "Flop")], [new("Shellkin", "Flop")]);

        // Before the start only passing is legal.
        Assert.Throws<ArgumentException>(() => t.Battle.Update(Choice.Move(1), Choice.Pass));
        t.Start();
        Assert.Throws<ArgumentException>(() => t.Battle.Update(Choice.Move(2), Choice.Move(1))); // empty slot
        Assert.Throws<ArgumentException>(() => t.Battle.Update(Choice.Switch(2), Choice.Move(1))); // no one to switch to
        Assert.Throws<ArgumentException>(() => t.Battle.Update(Choice.Move(1), Choice.Pass));
        t.Verify();
    }

    [Fact]
    public void Rejects_bad_party_setups()
    {
        Assert.Throws<ArgumentException>(() => Battle.Create(BattleTest.Data, [], [new("Shellkin", "Bump")], new Random.ScriptedRandom()));
        Assert.Throws<ArgumentException>(() => Battle.Create(BattleTest.Data, [new("Shellkin")], [new("Shellkin", "Bump")], new Random.ScriptedRandom()));
        Assert.Throws<ArgumentException>(() => Battle.Create(BattleTest.Data, [new("Shellkin", "Bump") { Hp = 999 }], [new("Shellkin", "Bump")], new Random.ScriptedRandom()));
        Assert.Throws<ArgumentException>(() => Battle.Create(BattleTest.Data, [new("Shellkin", "Bump") { Level = 0 }], [new("Shellkin", "Bump")], new Random.ScriptedRandom()));
        Assert.Throws<KeyNotFoundException>(() => Battle.Create(BattleTest.Data, [new("Nobody", "Bump")], [new("Shellkin", "Bump")], new Random.ScriptedRandom()));
    }

    // pkmn builds a random battle; any six creatures with four moves each give the same choices.
    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: choices")]
    [Source("core.asm:MoveSelectionMenu")]
    public void Choices_list_switches_then_moves()
    {
        CreatureSetup Four() => new("Gnawrat", "Bump", "Quick Jab", "Scratchy", "Heave");
        var t = new BattleTest(
            Enumerable.Range(0, 6).Select(_ => Four()).ToArray(),
            [new("Puffnurse", "Bump")]);
        t.Start();

        Assert.Equal(
            new[]
            {
                Choice.Switch(2), Choice.Switch(3), Choice.Switch(4), Choice.Switch(5), Choice.Switch(6),
                Choice.Move(1), Choice.Move(2), Choice.Move(3), Choice.Move(4),
            },
            t.Choices(Player.P1, ChoiceType.Move));
        Assert.Equal(
            new[] { Choice.Switch(2), Choice.Switch(3), Choice.Switch(4), Choice.Switch(5), Choice.Switch(6) },
            t.Choices(Player.P1, ChoiceType.Switch));
        Assert.Equal(new[] { Choice.Pass }, t.Choices(Player.P1, ChoiceType.Pass));
    }
}
