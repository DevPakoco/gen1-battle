using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Gen1Battle.Logging;
using Gen1Battle.State;

namespace Gen1Battle.Tests;

/// <summary>
/// Replays the battles in Fixtures/saved-battles.txt and checks that nothing about them changed. If you
/// changed the rules on purpose, run the tests once with the environment variable UPDATE_SAVED_BATTLES set
/// to 1 and review the changes to that file.
/// </summary>
public class SavedBattleTests
{
    private const int Battles = 50;
    private const int MaxTurns = 100;
    private const string FileName = "saved-battles.txt";

    [Fact]
    public void Saved_battles_have_not_changed()
    {
        string[] actual = Enumerable.Range(1, Battles).SelectMany(Play).ToArray();
        if (Environment.GetEnvironmentVariable("UPDATE_SAVED_BATTLES") == "1")
        {
            File.WriteAllLines(SourcePath(), actual);
            return;
        }

        string[] saved = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Fixtures", FileName));
        for (int i = 0; i < Math.Max(saved.Length, actual.Length); i++)
        {
            string? expected = saved.ElementAtOrDefault(i);
            string? found = actual.ElementAtOrDefault(i);
            Assert.True(
                expected == found,
                $"{FileName} line {i + 1} changed.{Environment.NewLine}  Saved: {expected}{Environment.NewLine}  Now:   {found}{Environment.NewLine}"
                + "If you meant to change the rules, see tests/README.md to update the file.");
        }
    }

    private static List<string> Play(int number)
    {
        var random = new RandomBattle(number);
        Battle battle = random.Battle;
        var lines = new List<string> { $"=== Battle {number}, seed {string.Join(' ', random.Seed)}" };
        lines.AddRange(random.P1.Select(c => "P1 " + Describe(c)));
        lines.AddRange(random.P2.Select(c => "P2 " + Describe(c)));

        BattleResult result = Update(Choice.Pass, Choice.Pass);
        while (!result.IsOver && battle.Turn < MaxTurns
            && random.Pick(Player.P1, result.P1) is Choice p1
            && random.Pick(Player.P2, result.P2) is Choice p2)
        {
            result = Update(p1, p2);
        }

        lines.Add($"Result: {result.Type}");
        return lines;

        BattleResult Update(Choice p1, Choice p2)
        {
            var log = new ListBattleLog();
            BattleResult next = battle.Update(p1, p2, log);
            lines.Add($"> {p1} / {p2}");
            lines.AddRange(log.Events.Select(Describe));
            return next;
        }
    }

    private static string Describe(CreatureSetup c) => $"{c.Species}, level {c.Level}: {string.Join(", ", c.Moves)}";

    // "MoveEvent { Source = p1:1, Move = 5, FromMove = 0 }" becomes "Move Source=p1:1 Move=[Payback]".
    private static string Describe(BattleEvent e)
    {
        string text = Regex.Replace(e.ToString(), @"^(\w+)Event \{ ?(.*?) ?\}$", "$1 $2").Replace(" = ", "=").Replace(",", "");
        text = Regex.Replace(text, @" (FromMove|Move|Species|Status|Arg1|Arg2)=0\b| Of=-| Reason=None", "");
        text = Regex.Replace(text, @"Move=(\d+)", m => $"Move=[{BattleTest.Data.GetMove(byte.Parse(m.Groups[1].Value)).Name}]");
        text = Regex.Replace(text, @"Species=(\d+)", m => $"Species={BattleTest.Data.GetSpecies(byte.Parse(m.Groups[1].Value)).Name}");
        return text.TrimEnd();
    }

    private static string SourcePath([CallerFilePath] string here = "") =>
        Path.Combine(Path.GetDirectoryName(here)!, "..", "Fixtures", FileName);
}
