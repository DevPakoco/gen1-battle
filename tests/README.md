# Tests

Run them all from the repo folder:

```
dotnet test
```

| Folder | What it tests |
|---|---|
| `Rules/` | Turns, damage, stats, status, fainting. Start with `BasicBattleTests.cs`. |
| `Moves/` | What each kind of move does. |
| `Glitches/` | Bugs of the original games that the engine reproduces. |
| `WholeBattles/` | Complete battles: random ones, and saved ones that must not change. |
| `Data/` | Loading the JSON data file. |
| `Support/` | Helpers the tests share. |
| `Fixtures/` | The creatures and moves the tests use, and the saved battles. |

## How a test works

A test fixes the luck, says what should happen, then plays a turn:

```csharp
// The rolls this battle will use, in order: no critical hit, lowest damage, the move hits.
var t = new BattleTest(
    [NoCrit, MinDamage, Hit],
    [new("Gnawrat", "Bump")],
    [new("Puffnurse", "Flop")]);

// What should happen.
t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Bump"), P2(1)));
t.ExpectedCreature(P2(1)).Hp -= 91;
t.ExpectedLog.Add(t.Damaged(P2(1)));
t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
t.ExpectedLog.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
t.ExpectedLog.Add(new TurnEvent(2));

// Play the turn, then check that every roll was used.
t.Update(Choice.Move(1), Choice.Move(1));
t.Verify();
```

`[Source]` names the cartridge routine a test checks, and `[PortedFrom]` the pkmn/engine test it comes from.

## Saved battles

`Fixtures/saved-battles.txt` holds 50 complete battles. A test replays them and fails if anything is different,
so you notice when a change affects battles you didn't mean to touch.

If you changed the rules on purpose, update the file and check the differences before you commit it:

```powershell
$env:UPDATE_SAVED_BATTLES = 1; dotnet test; $env:UPDATE_SAVED_BATTLES = $null
```

```bash
UPDATE_SAVED_BATTLES=1 dotnet test
```
