// Items, following pokeyellow engine/items/item_effects.asm as if each player were the one in front of
// the Game Boy. Link battles don't allow items, so players only have them if they are given a bag.
using Gen1Battle.Data;
using Gen1Battle.Logging;
using Gen1Battle.State;

namespace Gen1Battle;

public sealed partial class Battle
{
    /// <summary>The player has nothing left to do this turn, as if it had used an item.</summary>
    private static readonly Choice ItemAlreadyUsed = new(ChoiceType.Item, 0);

    /// <summary>
    /// The items <paramref name="player"/> can use now, one choice per item, target and (if the item needs
    /// one) move. <paramref name="request"/> is the kind of choice the last <see cref="BattleResult"/> asked
    /// for. Empty if the player has no bag or can't open it.
    /// </summary>
    public IReadOnlyList<Choice> GetItemChoices(Player player, ChoiceType request)
    {
        var result = new List<Choice>();
        Side side = GetSide(player);
        if (request != ChoiceType.Move || IsForced(side.Active))
        {
            return result;
        }

        for (int slot = 1; slot <= side.Bag.Length; slot++)
        {
            ItemEffect effect = Data.GetItem(side.Bag[slot - 1].Id).Effect;
            int targets = effect >= ItemEffect.XAttack ? 1 : side.Order.Length;
            (int firstMove, int lastMove) = effect == ItemEffect.RestorePP ? (1, 4) : (0, 0);
            for (int target = 1; target <= targets; target++)
            {
                for (int move = firstMove; move <= lastMove; move++)
                {
                    Choice choice = Choice.Item((byte)slot, (byte)target, (byte)move);
                    if (CanUseItem(side, choice))
                    {
                        result.Add(choice);
                    }
                }
            }
        }

        return result;
    }

    private bool CanUseItem(Side side, Choice choice)
    {
        ItemSlot slot = side.Bag[choice.Data - 1];
        if (slot.Count == 0)
        {
            return false;
        }

        ItemData item = Data.GetItem(slot.Id);
        Creature target = side.Get(choice.Target);
        bool hurt = !target.IsFainted && target.Hp != target.Stats.Hp;
        switch (item.Effect)
        {
            case ItemEffect.HealHp:
                return hurt;
            case ItemEffect.FullRestore:
                return hurt || (!target.IsFainted && target.Status != Status.None);
            case ItemEffect.Revive:
            case ItemEffect.MaxRevive:
                return target.IsFainted;
            case ItemEffect.RestorePP:
            case ItemEffect.RestoreAllPP:
                if (choice.Target == 1 && side.Active.Volatiles.Transform)
                {
                    return false;
                }

                return item.Effect == ItemEffect.RestorePP
                    ? CanRestorePP(target, choice.MoveSlot, item.Amount)
                    : Enumerable.Range(1, 4).Any(move => CanRestorePP(target, move, item.Amount));
            case ItemEffect.CurePoison:
            case ItemEffect.CureBurn:
            case ItemEffect.CureFreeze:
            case ItemEffect.CureSleep:
            case ItemEffect.CureParalysis:
            case ItemEffect.CureAny:
                return (target.Status & CuredStatus(item.Effect)) != 0;
            default:
                return true; // The rest can always be used, even if they do nothing.
        }
    }

    private static byte CuredStatus(ItemEffect effect) => effect switch
    {
        ItemEffect.CurePoison => Status.Poison,
        ItemEffect.CureBurn => Status.Burn,
        ItemEffect.CureFreeze => Status.Freeze,
        ItemEffect.CureSleep => Status.SleepMask,
        ItemEffect.CureParalysis => Status.Paralysis,
        _ => 255,
    };

    // Items are used in the menu, before anyone moves. The turn order is then worked out as usual, so the
    // user takes its poison, burn and Leech Seed damage when it would have moved.
    private void UseItems(ref Choice c1, ref Choice c2)
    {
        bool asleep1 = Status.IsAsleep(GetSide(Player.P1).Stored.Status);
        bool asleep2 = Status.IsAsleep(GetSide(Player.P2).Stored.Status);
        if (c1.Type == ChoiceType.Item)
        {
            UseItem(Player.P1, c1);
        }

        if (c2.Type == ChoiceType.Item)
        {
            UseItem(Player.P2, c2);
        }

        if (WokeUpTooLate(Player.P1, c1, asleep1))
        {
            c1 = ItemAlreadyUsed;
        }

        if (WokeUpTooLate(Player.P2, c2, asleep2))
        {
            c2 = ItemAlreadyUsed;
        }
    }

    // core.asm UseBagItem.
    private void UseItem(Player player, Choice choice)
    {
        Side side = GetSide(player);
        if (choice == ItemAlreadyUsed)
        {
            UseUpTrappingAttack(side);
            return;
        }

        ref ItemSlot slot = ref side.Bag[choice.Data - 1];
        ItemData item = Data.GetItem(slot.Id);
        Creature target = side.Get(choice.Target);
        var ident = new Ident(player, side.Order[choice.Target - 1]);
        _log.Write(new ItemEvent(player, item.Id, ident));

        // The other player's Poké Flute can wake the target first.
        if (!CanUseItem(side, choice))
        {
            _log.Write(new FailEvent(ident, FailReason.None));
            return;
        }

        if (item.Effect != ItemEffect.PokeFlute)
        {
            slot.Count--;
        }

        ref Volatiles v = ref side.Active.Volatiles;
        switch (item.Effect)
        {
            case ItemEffect.HealHp:
                RestoreHp(ident, target, item.Amount == 0 ? target.Stats.Hp : item.Amount);
                break;
            case ItemEffect.FullRestore when target.Hp == target.Stats.Hp:
                CureStatus(side, choice.Target, ident);
                break;
            case ItemEffect.FullRestore:
                // GLITCH: unlike a Full Heal, this leaves the stats and the Toxic condition as they are.
                if (target.Status != Status.None)
                {
                    _log.Write(new CureStatusEvent(ident, target.Status, CureStatusReason.Message));
                    target.Status = Status.None;
                }

                RestoreHp(ident, target, target.Stats.Hp);
                break;
            case ItemEffect.Revive:
                RestoreHp(ident, target, target.Stats.Hp / 2);
                break;
            case ItemEffect.MaxRevive:
                RestoreHp(ident, target, target.Stats.Hp);
                break;
            case ItemEffect.RestorePP:
                RestorePP(target, choice.MoveSlot, item.Amount);
                CopyPPToActive(side, choice.Target);
                break;
            case ItemEffect.RestoreAllPP:
                for (int move = 1; move <= 4; move++)
                {
                    RestorePP(target, move, item.Amount);
                }

                CopyPPToActive(side, choice.Target);
                break;
            case ItemEffect.XAttack:
                Boost(player, StageStat.Attack, 1, BoostReason.Attack);
                break;
            case ItemEffect.XDefend:
                Boost(player, StageStat.Defense, 1, BoostReason.Defense);
                break;
            case ItemEffect.XSpeed:
                Boost(player, StageStat.Speed, 1, BoostReason.Speed);
                break;
            case ItemEffect.XSpecial:
                Boost(player, StageStat.Special, 1, BoostReason.Special);
                break;
            case ItemEffect.XAccuracy:
                if (!v.XAccuracy)
                {
                    v.XAccuracy = true;
                    _log.Write(new StartEvent(ident, StartReason.XAccuracy));
                }

                break;
            case ItemEffect.GuardSpec:
                if (!v.Mist)
                {
                    v.Mist = true;
                    _log.Write(new StartEvent(ident, StartReason.Mist));
                }

                break;
            case ItemEffect.DireHit:
                if (!v.FocusEnergy)
                {
                    v.FocusEnergy = true;
                    _log.Write(new StartEvent(ident, StartReason.FocusEnergy));
                }

                break;
            case ItemEffect.PokeFlute:
                WakeEveryone();
                break;
            default:
                CureStatus(side, choice.Target, ident);
                break;
        }

        UseUpTrappingAttack(side);
    }

    // A trapping move goes on while its user uses items.
    private static void UseUpTrappingAttack(Side side)
    {
        ref Volatiles v = ref side.Active.Volatiles;
        if (v.Binding)
        {
            v.Attacks--;
            v.Binding = v.Attacks != 0;
        }
    }

    private void RestoreHp(Ident ident, Creature target, int amount)
    {
        target.Hp = (ushort)Math.Min(target.Hp + amount, target.Stats.Hp);
        _log.Write(new HealEvent(ident, target.Hp, target.Stats.Hp, target.Status, HealReason.None));
    }

    // item_effects.asm ItemUseMedicine .cureStatusAilment.
    private void CureStatus(Side side, byte position, Ident ident)
    {
        Creature target = side.Get(position);
        _log.Write(new CureStatusEvent(ident, target.Status, CureStatusReason.Message));
        target.Status = Status.None;
        if (position == 1)
        {
            // GLITCH: the stats are restored from the stored ones, which undoes stat changes (but not
            // their stages) and a Transform's copied stats.
            side.Active.Volatiles.Toxic = false;
            side.Active.Stats = target.Stats;
        }
    }

    private void WakeEveryone()
    {
        foreach (Player player in new[] { Player.P1, Player.P2 })
        {
            IReadOnlyList<Creature> party = GetSide(player).Party;
            for (int i = 0; i < party.Count; i++)
            {
                if (Status.IsAsleep(party[i].Status))
                {
                    _log.Write(new CureStatusEvent(new Ident(player, (byte)(i + 1)), party[i].Status, CureStatusReason.Message));
                    party[i].Status = (byte)(party[i].Status & ~Status.SleepMask);
                }
            }
        }
    }

    private int MaxPP(Creature creature, int move) =>
        Data.GetMove(creature.Moves[move - 1].Id).GetMaxPP(creature.PPUps[move - 1]);

    // item_effects.asm ItemUsePPRestore .restorePP.
    private bool CanRestorePP(Creature target, int move, byte amount)
    {
        MoveSlot slot = target.Moves[move - 1];
        if (slot.IsEmpty)
        {
            return false;
        }

        // GLITCH: Max Ether and Max Elixir can be wasted on a move with full PP if it has PP Ups.
        return slot.PP != MaxPP(target, move) || (amount == 0 && target.PPUps[move - 1] > 0);
    }

    private void RestorePP(Creature target, int move, byte amount)
    {
        if (CanRestorePP(target, move, amount))
        {
            int max = MaxPP(target, move);
            target.Moves[move - 1].PP = (byte)(amount == 0 ? max : Math.Min(target.Moves[move - 1].PP + amount, max));
        }
    }

    private static void CopyPPToActive(Side side, byte position)
    {
        if (position == 1)
        {
            for (int i = 0; i < 4; i++)
            {
                side.Active.Moves[i].PP = side.Stored.Moves[i].PP;
            }
        }
    }

    // Both players choose at the same time, so a creature that had no move to choose because it was asleep
    // loses its turn if a Poké Flute wakes it. It can still continue a move it had started.
    private bool WokeUpTooLate(Player player, Choice choice, bool wasAsleep)
    {
        ActiveCreature active = GetSide(player).Active;
        return choice.Type == ChoiceType.Move && wasAsleep && !Status.IsAsleep(GetSide(player).Stored.Status)
            && !IsForced(active) && !active.Volatiles.Bide && !active.Volatiles.Binding;
    }
}
