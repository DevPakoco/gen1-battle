// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Sending out the first creatures.</summary>
public class StartTests
{
    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: start (first fainted)")]
    [Source("core.asm:StartBattle")]
    public void Sends_out_the_first_creature_with_HP_left()
    {
        var t = new BattleTest(
            [new("Sparkmouse", "Zap") { Hp = 0 }, new("Leafling", "Bump")],
            [new("Emberpup", "Scratchy") { Hp = 0 }, new("Shellkin", "Bump")]);

        t.ExpectedLog.Add(t.Switched(P1(2)));
        t.ExpectedLog.Add(t.Switched(P2(2)));
        t.ExpectedLog.Add(new TurnEvent(1));

        Assert.Equal(BattleResult.Default, t.Update(Choice.Pass, Choice.Pass));
        t.Verify();

        // The send-out swaps party positions 1 and 2.
        Assert.Equal(new byte[] { 2, 1 }, t.Battle.GetSide(Player.P1).Order);
        Assert.Equal(P1(2), t.Battle.ActiveIdent(Player.P1));
    }

    [Theory]
    [PortedFrom("pkmn/engine gen1/test.zig: start (all fainted)")]
    [InlineData(false, true, ResultType.Win)]
    [InlineData(true, false, ResultType.Lose)]
    [InlineData(true, true, ResultType.Tie)]
    public void Ends_at_once_when_a_side_has_no_HP_left(bool p1Fainted, bool p2Fainted, ResultType expected)
    {
        var t = new BattleTest(
            [new("Leafling", "Bump") { Hp = p1Fainted ? (ushort)0 : null }],
            [new("Emberpup", "Scratchy") { Hp = p2Fainted ? (ushort)0 : null }]);

        BattleResult result = t.Update(Choice.Pass, Choice.Pass);

        Assert.Equal(expected, result.Type);
        Assert.Empty(t.ActualLog);
        t.Verify();
        Assert.Throws<InvalidOperationException>(() => t.Battle.Update(Choice.Pass, Choice.Pass));
    }
}
