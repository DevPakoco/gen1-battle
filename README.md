# Gen1Battle

A C# engine for turn-based creature battles with the **Generation I** rules, matching the original games'
link battles down to their bugs. The same seed and the same choices always give the same battle.

It has no dependencies, and you bring your own creatures and moves in a JSON file.

## Try it

You only need the [.NET SDK](https://dotnet.microsoft.com/download), version 8 or newer. Play a battle in the
console with made-up creatures:

```
dotnet run --project samples/Gen1Battle.Demo
```

Add `-- --auto` to watch the computer play itself. To change the creatures, edit
[demo-data.json](samples/Gen1Battle.Demo/demo-data.json) and the teams in
[Program.cs](samples/Gen1Battle.Demo/Program.cs).

## Use it in your project

Copy `src/Gen1Battle.Engine` (or this whole repo) next to your project and reference it:

```
dotnet add reference ../Gen1Battle.Engine/Gen1Battle.Engine.csproj
```

In Godot, keep the engine outside your Godot project's folder. Otherwise Godot compiles its files a second time.

Then create a battle and give it one choice per player until it's over:

```csharp
using Gen1Battle;
using Gen1Battle.Data;
using Gen1Battle.Logging;
using Gen1Battle.Random;
using Gen1Battle.State;

GameData data = GameDataLoader.LoadFile("my-data.json");
var battle = Battle.Create(
    data,
    [new CreatureSetup("Cindercub", "Fireball", "Slam") { Level = 50 }],
    [new CreatureSetup("Puddlefin", "Water Jet") { Level = 50 }],
    new Gen1Random([1, 2, 3, 4, 5, 6, 7, 8, 9])); // The seed: 9 bytes, each 0–252.

var log = new ListBattleLog();
var choices = new Choice[Battle.MaxChoices];
BattleResult result = battle.Update(Choice.Pass, Choice.Pass, log); // Sends out the first creatures.
while (!result.IsOver)
{
    // This takes the first legal choice. Your game would ask the player instead.
    battle.GetChoices(Player.P1, result.P1, choices);
    Choice p1 = choices[0];
    battle.GetChoices(Player.P2, result.P2, choices);
    Choice p2 = choices[0];
    result = battle.Update(p1, p2, log);
}
```

- `Choice.Move(slot)` uses move 1–4. Slot 0 is Struggle, or a move the creature can't stop using.
  `Choice.Switch(position)` switches to party position 2–6.
- To use items, give a player a bag (see [Items](#items)).
- `BattleResult` is from Player 1's view. While the battle continues, `P1` and `P2` say what kind of choice each
  player makes next.
- The log receives what happened as events (`MoveEvent`, `DamageEvent`...). Write your own `IBattleLog` to update
  your screen, as the demo's [ConsoleBattleLog.cs](samples/Gen1Battle.Demo/ConsoleBattleLog.cs) does.

### Items

Link battles don't allow items, so players only have them if you give them a bag:

```csharp
var battle = Battle.Create(data, team1, team2, random, p1Bag: [new ItemSetup("Berry Tonic", 3)]);

// Each turn, next to GetChoices: what the player can use now, and on which creature.
IReadOnlyList<Choice> items = battle.GetItemChoices(Player.P1, result.P1);
```

Pass one of those choices to `Update`. Using an item takes the player's turn, and it happens before anyone moves.
`battle.GetSide(Player.P1).Bag` has what is left.

PP items need to know the PP Ups of each creature. The default is three on every move, so set
`CreatureSetup.PPUps` to 0 for creatures without any.

### Sitting out a turn

**This isn't in the original games.** If your game has turns where only one player acts, the other one can use
`Choice.Idle`. `GetChoices` never lists it, so nothing changes if you don't use it.

```csharp
if (battle.CanIdle(Player.P2, result.P2))
    result = battle.Update(p1, Choice.Idle, log);
```

A creature can't idle while it recharges, uses Rage or Thrash, or is in the middle of a two-turn move. Use
`Choice.Move(0)` then, which continues the move. [docs/mechanics.md](docs/mechanics.md#idling) has the details.

### Bugs that broke the original games

Some bugs froze the original games, or made the two Game Boys of a link battle disagree. Here the battle goes on, and
the log gets a `FatalGlitchEvent` that says which bug it was and who caused it. You could use it for achievements:

```csharp
foreach (FatalGlitchEvent e in log.Events.OfType<FatalGlitchEvent>())
    Console.WriteLine($"{e.Who.Player} found {e.Glitch}!");
```

[FatalGlitch.cs](src/Gen1Battle.Engine/Logging/FatalGlitch.cs) describes them all.

## Your own creatures, moves and items

Everything is in one JSON file. Copy [demo-data.json](samples/Gen1Battle.Demo/demo-data.json) to start yours.

```jsonc
{
  "species": [
    { "name": "...", "types": ["Fire"], "baseStats": { "hp": 39, "attack": 52, "defense": 43, "speed": 65, "special": 50 } }
  ],
  "moves": [
    { "name": "...", "type": "Normal", "power": 40, "accuracy": 100, "pp": 35,
      "effect": "None",   // optional, see src/Gen1Battle.Engine/Data/MoveEffect.cs
      "tag": "None",      // optional, see below
      "target": "Foe" }   // optional, "Foe" or "Self"; only affects the log
  ],
  "typeChart": [
    { "attacker": "Water", "defender": "Fire", "multiplier": 2 }  // 0, 0.5 or 2; neutral pairs omitted; order matters
  ],
  "items": [            // optional
    { "name": "...",
      "effect": "HealHp",  // see src/Gen1Battle.Engine/Data/ItemData.cs
      "amount": 20 }       // HP or PP restored; leave it out to restore everything
  ]
}
```

A creature's or move's id is its position in the list, starting at 1. Metronome picks moves by id, so keep the
original order if you want it to match the original games.

Types: `Normal Fighting Flying Poison Ground Rock Bug Ghost Fire Water Grass Electric Psychic Ice Dragon`.

`tag` marks the moves the cartridge recognises by id rather than by effect. Each tag is used by at
most one move: `QuickAttack`, `Counter`, `Struggle` (needed whenever a creature runs out of PP),
`SonicBoom`, `DragonRage`, `SeismicToss`, `NightShade`, `Psywave`. The last five go with
`"effect": "SpecialDamage"` (the loader checks both ways). Three more tags need a matching effect:
`Toxic` (poisons badly, `"Poison"`), `Rest` (heals fully and sleeps, `"Heal"`) and `Dig` (invulnerable
while charging, `"Charge"`). Fly has its own effect, `"Fly"`, instead of a tag.

`typeChart` order: the engine applies matching pairs in file order, as the cartridge walks its
table. With a dual-typed defender that one type resists and the other is weak to, the order
changes the rounding, so keep the cartridge's table order.

The demo's creatures are made up. The tests' creatures have made-up names but the stats and types of real ones, so
the results can be checked. If you use real names, keep them out of the repo: git ignores the `data/` folder for that.

## Tests and how it works

- `dotnet test` runs the tests. [tests/README.md](tests/README.md) explains them.
- [docs/mechanics.md](docs/mechanics.md) explains the rules the engine follows and why.

## Licence and credits

[MIT](LICENSE). The engine ports design, logic and tests from [pkmn/engine](https://github.com/pkmn/engine) and
was cross-checked with [Pokémon Showdown](https://github.com/smogon/pokemon-showdown), both MIT; keep
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) with any copy. The
[pret/pokeyellow](https://github.com/pret/pokeyellow) disassembly was used only as a reference: none of its code or
data is copied here.
