// A small battle to play in the console.
//
//   dotnet run --project samples/Gen1Battle.Demo               play against the computer
//   dotnet run --project samples/Gen1Battle.Demo -- 42         play battle number 42 (same teams and luck)
//   dotnet run --project samples/Gen1Battle.Demo -- --auto     watch the computer play itself
using System.Globalization;
using Gen1Battle;
using Gen1Battle.Data;
using Gen1Battle.Demo;
using Gen1Battle.Random;
using Gen1Battle.State;

bool auto = args.Contains("--auto");
int number = args.Select(a => int.TryParse(a, CultureInfo.InvariantCulture, out int n) ? n : -1).FirstOrDefault(n => n >= 0, Random.Shared.Next(10_000));
var random = new Random(number);

// 1. Load the game data. Change demo-data.json to add your own creatures and moves.
GameData data = GameDataLoader.LoadFile(Path.Combine(AppContext.BaseDirectory, "demo-data.json"));

// 2. Choose the teams.
CreatureSetup[] roster =
[
    new("Cindercub", "Fireball", "Quick Pounce", "Sharpen") { Level = 50 },
    new("Mossback", "Leaf Cutter", "Sleep Spores", "Drain Root") { Level = 50 },
    new("Puddlefin", "Water Jet", "Slam", "Bubble Wall") { Level = 50 },
    new("Voltwing", "Spark", "Gust", "Jolt") { Level = 50 },
    new("Gravelgut", "Rock Throw", "Quake", "Slam") { Level = 50 },
    new("Mindmoth", "Mind Beam", "Daze", "Recover") { Level = 50 },
    new("Gloomcap", "Venom Spit", "Bad Toxin", "Drain Root") { Level = 50 },
    new("Brawlbear", "Uppercut", "Reckless Charge", "Sharpen") { Level = 50 },
];
random.Shuffle(roster);

// 3. Create the battle. The same seed and the same choices always give the same battle.
byte[] seed = new byte[Gen1Random.Length];
for (int i = 0; i < seed.Length; i++)
{
    seed[i] = (byte)random.Next(Gen1Random.MaxSeedByte + 1);
}

// Only you have items. Leave out the bag for a battle without them.
ItemSetup[] bag = [new("Berry Tonic", 3), new("Cure-All Salve"), new("Spark of Life"), new("Attack Drops", 2)];
var battle = Battle.Create(data, roster[..3], roster[3..6], new Gen1Random(seed), bag);
var log = new ConsoleBattleLog(battle);
Console.WriteLine($"Battle number {number}");

// 4. The first update sends out the creatures. After that, each update takes one choice per player.
BattleResult result = battle.Update(Choice.Pass, Choice.Pass, log);
while (!result.IsOver)
{
    Choice? mine = auto ? PickForComputer(Player.P1, result.P1) : Ask(result.P1);
    if (mine is null)
    {
        Console.WriteLine("Bye!");
        return;
    }

    result = battle.Update(mine.Value, PickForComputer(Player.P2, result.P2), log);
}

Console.WriteLine();
Console.WriteLine(result.Type switch
{
    ResultType.Win => "You win!",
    ResultType.Lose => "You lose!",
    ResultType.Tie => "It's a tie!",
    _ => "The original game would have frozen here, so the battle ends.",
});

Choice[] Choices(Player player, ChoiceType request)
{
    var buffer = new Choice[Battle.MaxChoices];
    return buffer[..battle.GetChoices(player, request, buffer)];
}

// The computer picks a random move and only switches when it has to.
Choice PickForComputer(Player player, ChoiceType request)
{
    Choice[] choices = Choices(player, request);
    Choice[] moves = choices.Where(c => c.Type == ChoiceType.Move).ToArray();
    Choice[] options = moves.Length > 0 ? moves : choices;
    return options[random.Next(options.Length)];
}

Choice? Ask(ChoiceType request)
{
    Choice[] choices = Choices(Player.P1, request)
        .Concat(battle.GetItemChoices(Player.P1, request))
        .OrderBy(c => c.Type) // Moves, then switches, then items.
        .ToArray();
    if (choices.Length == 1)
    {
        return choices[0];
    }

    Console.WriteLine();
    Console.WriteLine($"  Foe:  {log.Summary(Player.P2)}");
    Console.WriteLine($"  You:  {log.Summary(Player.P1)}");
    for (int i = 0; i < choices.Length; i++)
    {
        Console.WriteLine($"  {i + 1}. {Label(choices[i])}");
    }

    while (true)
    {
        Console.Write("Your choice (q to quit): ");
        string? line = Console.ReadLine()?.Trim();
        if (line is null or "q")
        {
            return null;
        }

        if (int.TryParse(line, CultureInfo.InvariantCulture, out int n) && n >= 1 && n <= choices.Length)
        {
            return choices[n - 1];
        }
    }
}

string Label(Choice choice)
{
    Side side = battle.GetSide(Player.P1);
    if (choice.Type == ChoiceType.Switch)
    {
        Creature c = side.Get(choice.Data);
        return $"Switch to {c.Species.Name} ({c.Hp}/{c.Stats.Hp} HP)";
    }

    if (choice.Type == ChoiceType.Item)
    {
        ItemSlot item = side.Bag[choice.Data - 1];
        return $"Use {data.GetItem(item.Id).Name} on {side.Get(choice.Target).Species.Name} ({item.Count} left)";
    }

    if (choice.Data == 0)
    {
        return "Keep going";
    }

    MoveSlot slot = side.Active.Moves[choice.Data - 1];
    MoveData move = data.GetMove(slot.Id);
    return $"{move.Name} ({move.Type}, {slot.PP} PP)";
}
