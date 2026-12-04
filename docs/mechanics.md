# How the engine behaves, and why

The engine follows **Pokémon Yellow link battles**. When sources disagree, the
[pokeyellow](https://github.com/pret/pokeyellow) disassembly decides. Code comments name the cartridge
routine they reproduce, such as `core.asm: CriticalHitTest`.

- [Random numbers](#random-numbers)
- [Every roll](#every-roll)
- [Order within a turn](#order-within-a-turn)
- [Items](#items)
- [Idling](#idling)
- [Decisions](#decisions)
- [Not included](#not-included)

## Random numbers

In a link battle both Game Boys share a list of random bytes, so the same seed and the same choices always
give the same battle. `Gen1Random` is that generator:

- The seed is 9 bytes, each 0–252. (The cartridge exchanges 10 but never reads the last.)
- Each roll returns the next byte. After the ninth, every byte `b` becomes `(5 × b + 1) mod 256` and reading
  starts again.
- The first nine rolls can't be 253–255, so the 1/256 miss can't happen at the very start of a battle.

Player 1 is the external-clock Game Boy. This only matters for speed ties.

To match the cartridge, the engine must make the same rolls in the same order.

## Every roll

`X` is one random byte. "Re-roll" uses another one. Code comments use these numbers.

| # | Roll | Rule |
|---|---|---|
| R1 | Speed tie | Player 1 goes first if `X < 128`. |
| R3 | Confusion | Hurts itself if `X >= 128`. |
| R4 | Full paralysis | Can't move if `X < 63`. |
| R5 | Confusion after Thrash | `(X & 3) + 2` turns. |
| R6 | Thrash / Petal Dance length | `(X & 1) + 2` turns. Rolled before damage. |
| R7 | Trapping move length | `(X & 3) + 2` attacks in total; if `X & 3` is 2 or 3, re-roll once and use the new value. Rolled before damage. |
| R8 | Critical hit | Rotate `X` left 3 bits; critical if below the rate. No roll for moves with power 0 or set damage. |
| R9 | Damage | Rotate `X` right 1 bit, re-roll until it is 217 or more, then `damage × X / 255`. No roll if damage is below 2. |
| R10 | Hit or miss | Hits if `X < accuracy`, so even 255 misses 1 time in 256. No roll if the move can't miss or can't hit. |
| R11 | Psywave damage | Re-roll until `X < level × 1.5` and isn't 0. |
| R12 | Number of hits | As R7. Two-hit moves don't roll. |
| R13 | Burn, freeze or paralysis chance | `X < 26` (10%) or `X < 77` (30%). |
| R14 | Poison chance | `X < 52` (20%) or `X < 103` (40%). |
| R15 | Flinch chance | `X < 26` (10%) or `X < 77` (30%). |
| R16 | Stat drop chance | `X < 85` (33%). |
| R17 | Confusion chance | `X < 25` (10%). |
| R18 | Confusion length | `(X & 3) + 2` turns. |
| R19 | Sleep length | Re-roll until `X & 7` isn't 0; that is the number of turns. |
| R20 | Bide length | `(X & 1) + 2` turns. |
| R21 | Move to Disable | Re-roll until `X & 3` is a slot with a move that has PP. |
| R22 | Disable length | `(X & 7) + 1` turns. |
| R23 | Move to Mimic | Re-roll until `X & 3` is a slot with a move. |
| R24 | Metronome | Re-roll until `X` is the id of a move other than Metronome and Struggle. |

## Order within a turn

1. Items, then switches.
2. Turn order: Quick Attack first, Counter last, otherwise by Speed (**R1** on a tie).
3. The first creature moves, then takes poison, burn and Leech Seed damage. Then the second one does the same.
   The turn stops if a creature faints.

When a creature moves:

1. Sleep, freeze, trapped, flinch, recharge and Disable checks (no rolls).
2. Confusion (**R3**), then paralysis (**R4**).
3. Status moves run their effect and stop here.
4. Thrash or trapping length (**R6**, **R7**).
5. Critical hit (**R8**), damage (**R9**), hit or miss (**R10**).
6. Side effects (**R13–R18**), if the target is still standing.

## Items

Link battles don't allow items, so these are the rules for the player in the original games' other battles,
applied to both players. Computer opponents had slightly different ones.

- Items are used before anyone moves, Player 1's first. The user then does nothing, but takes its poison, burn and
  Leech Seed damage when it would have moved.
- They can't be used while the creature recharges, uses Rage or Thrash, or is in the middle of a two-turn move.
- A trapping move goes on while its user uses items: the target still can't move, and each item uses up one attack.
- Both players choose at the same time, so a creature that had no move to choose (asleep or trapped) loses the
  turn even if an item frees it.

Bugs of the original games that the engine keeps:

- Curing the status of the active creature also resets its stats, but not its stat stages.
- A Full Restore does that only if HP is full. Otherwise the Speed or Attack lost to paralysis or a burn stays lost.
- A Dire Hit lowers the critical hit rate, as Focus Energy does.
- A Max Ether can be wasted on a move with full PP if the move has PP Ups.

## Idling

`Choice.Idle` is **not in the original games**. It lets a player sit out a turn, for games built on the engine where
only one player may act. It works like using an item that does nothing:

- The creature doesn't move, so it isn't checked for sleep, paralysis or confusion. A turn of sleep or confusion
  doesn't pass either.
- It still takes poison, burn and Leech Seed damage when it would have moved.
- It isn't allowed when items aren't.
- A trapping move goes on and uses up one attack.
- It writes nothing to the log.

## Decisions

Where the sources disagree, or where the two Game Boys would:

| Topic | What the engine does |
|---|---|
| Cartridge freezes and desyncs | The battle goes on, and the log gets a `FatalGlitchEvent`. [FatalGlitch.cs](../src/Gen1Battle.Engine/Logging/FatalGlitch.cs) says what happens after each one. |
| Yellow vs Red/Blue | Follows Yellow in both places where link battles differ: a move that can flinch clears the target's recharge even when it doesn't flinch, and PP Ups don't stop Struggle from being offered. |
| Critical hits after Transform | Use the base Speed of the species transformed into. |
| Moves with power 0 | Make no critical hit roll. pkmn/engine makes one and ignores it. |
| Disable | Blocks the move itself, even if Transform puts another move in its slot. |
| Trapping moves | Continue from any move slot when the target switches out. |
| One-hit KO moves | Have the power your data gives them (1 on the cartridge), so Counter accepts the Normal ones. |
| Type chart | Applied in the order of your data file. The order can change the rounding. |
| Thawing | Any Fire move with a burn, freeze or paralysis chance thaws its target. |
| Both select Counter | Both fail, as on the cartridge. |
| Turn limit | The battle ends in a tie at turn 65,535. The cartridge has no limit. |
| Freezing a creature that must recharge | The two Game Boys disagree. The engine keeps the recharge, as pkmn/engine does. |

## Not included

- Wild battles, running, catching, experience and the computer opponent's choices.
- Items for those (Poké Balls, Poké Doll) or for outside battles, and the stat boosts from badges.
- Rules added by simulators or tournaments, such as Sleep Clause and turn limits.
- Yellow's Colosseum 2 rules (shorter sleep, Blizzard freezes less often).
