// Status effects: sleep, freeze, paralysis, burn, poison, confusion and flinch, both as a move's main
// effect and as a secondary chance. Ported from pkmn/engine src/lib/gen1/mechanics.zig
// (`Effects.sleep`, `paralyze`, `poison`, `confusion`, `burnChance`, `freezeChance`,
// `paralyzeChance`, `flinchChance`; MIT, Copyright (c) 2021-2026 pkmn contributors; see
// THIRD_PARTY_NOTICES.md), cartridge mode only, and checked against pokeyellow
// engine/battle/effects.asm and move_effects/paralyze.asm.
using Gen1Battle.Data;
using Gen1Battle.Logging;
using Gen1Battle.Rules;
using Gen1Battle.State;

namespace Gen1Battle;

public sealed partial class Battle
{
    // effects.asm SleepEffect. Works through a Substitute.
    private void SleepEffect(Player player, MoveData move)
    {
        Side foe = GetFoe(player);
        Creature foeStored = foe.Stored;
        Ident foeIdent = ActiveIdent(player.Foe());

        // A recharging target is put to sleep without the status or hit checks.
        if (!foe.Active.Volatiles.Recharging)
        {
            if (foeStored.Status != Status.None)
            {
                _log.Write(new FailEvent(foeIdent, Status.IsAsleep(foeStored.Status) ? FailReason.Sleep : FailReason.None));
                return;
            }

            if (!CheckHit(player, move))
            {
                return;
            }
        }

        foe.Active.Volatiles.Recharging = false;
        foeStored.Status = Status.Sleep(Rolls.SleepDuration(this));
        _log.Write(new StatusEvent(foeIdent, foeStored.Status, StatusReason.From, GetSide(player).LastSelectedMove));
    }

    // move_effects/paralyze.asm ParalyzeEffect_. Ignores Substitutes.
    private void ParalyzeEffect(Player player, MoveData move)
    {
        Side foe = GetFoe(player);
        Creature foeStored = foe.Stored;
        Ident foeIdent = ActiveIdent(player.Foe());

        if (foeStored.Status != Status.None)
        {
            _log.Write(new FailEvent(foeIdent, Status.IsParalyzed(foeStored.Status) ? FailReason.Paralysis : FailReason.None));
            return;
        }

        // Only an Electric move checks for type immunity (Thunder Wave, not Glare or Stun Spore).
        if (move.Type == CreatureType.Electric && IsImmune(move.Type, foe.Active))
        {
            _log.Write(new ImmuneEvent(foeIdent));
            return;
        }

        if (!CheckHit(player, move))
        {
            return;
        }

        foeStored.Status = Status.Paralysis;
        ApplyStatusPenalty(foeStored.Status, ref foe.Active.Stats);
        _log.Write(new StatusEvent(foeIdent, foeStored.Status, StatusReason.None));
    }

    // effects.asm PoisonEffect: the Poison status move (with an accuracy roll) and the
    // secondary poison chance (with its own roll instead).
    private void PoisonEffect(Player player, MoveData move)
    {
        Side foe = GetFoe(player);
        Creature foeStored = foe.Stored;
        Ident foeIdent = ActiveIdent(player.Foe());
        bool primary = move.Effect == MoveEffect.Poison;

        if (foe.Active.Volatiles.Substitute)
        {
            if (primary)
            {
                _log.Write(new FailEvent(foeIdent, FailReason.None));
            }

            return;
        }

        if (foeStored.Status != Status.None)
        {
            if (primary)
            {
                _log.Write(new FailEvent(foeIdent, Status.IsPoisoned(foeStored.Status) ? FailReason.Poison : FailReason.None));
            }

            return;
        }

        if (foe.Active.HasType(CreatureType.Poison))
        {
            if (primary)
            {
                _log.Write(new ImmuneEvent(foeIdent));
            }

            return;
        }

        if (primary ? !CheckHit(player, move) : !Rolls.PoisonChance(this, low: move.Effect == MoveEffect.PoisonChance1))
        {
            return;
        }

        foeStored.Status = Status.Poison;
        if (primary && move.Tag == MoveTag.Toxic)
        {
            ref Volatiles v = ref foe.Active.Volatiles;
            v.Toxic = true;
            v.ToxicCounter = 0;
        }

        _log.Write(new StatusEvent(foeIdent, foeStored.Status, StatusReason.None));
    }

    // effects.asm ConfusionEffect / ConfusionSideEffect. The secondary chance is not blocked
    // by a Substitute.
    private void ConfusionEffect(Player player, MoveData move)
    {
        Side foe = GetFoe(player);
        ref Volatiles v = ref foe.Active.Volatiles;

        if (move.Effect == MoveEffect.ConfusionChance)
        {
            if (!Rolls.ConfusionChance(this))
            {
                return;
            }
        }
        else
        {
            if (v.Substitute)
            {
                _log.Write(new FailEvent(ActiveIdent(player.Foe()), FailReason.None));
                return;
            }

            if (!CheckHit(player, move))
            {
                return;
            }
        }

        // Already confused: nothing happens, and nothing is logged.
        if (v.Confusion)
        {
            return;
        }

        v.Confusion = true;
        v.ConfusionTurns = Rolls.ConfusionDuration(this);
        _log.Write(new StartEvent(ActiveIdent(player.Foe()), StartReason.Confusion));
    }

    // effects.asm FreezeBurnParalyzeEffect and CheckDefrost.
    private void FreezeBurnParalyzeChance(Player player, MoveData move)
    {
        Side foe = GetFoe(player);
        Creature foeStored = foe.Stored;
        Ident foeIdent = ActiveIdent(player.Foe());

        if (foe.Active.Volatiles.Substitute)
        {
            return;
        }

        if (foeStored.Status != Status.None)
        {
            // CheckDefrost: a Fire move with one of these effects thaws a frozen target. pkmn only
            // does this for burn chances, which is the same for the cartridge's own moves.
            // GLITCH: if the thawed creature is slower, its choice was made while frozen (Freeze
            // top move selection glitch, see ExecuteMove).
            if (Status.IsFrozen(foeStored.Status) && move.Type == CreatureType.Fire)
            {
                _log.Write(new CureStatusEvent(foeIdent, foeStored.Status, CureStatusReason.Message));
                foeStored.Status = Status.None;
            }

            return;
        }

        // An Ice move can't freeze an Ice type, a Normal move can't paralyse a Normal type, etc.
        if (foe.Active.HasType(move.Type))
        {
            return;
        }

        bool low = move.Effect is MoveEffect.BurnChance1 or MoveEffect.ParalyzeChance1 or MoveEffect.FreezeChance;
        if (!Rolls.SecondaryChance(this, low))
        {
            return;
        }

        switch (move.Effect)
        {
            case MoveEffect.BurnChance1:
            case MoveEffect.BurnChance2:
                foeStored.Status = Status.Burn;
                ApplyStatusPenalty(foeStored.Status, ref foe.Active.Stats);
                break;
            case MoveEffect.FreezeChance:
                // GLITCH: the target's Hyper Beam recharge is not cleared ("Hyper Beam + Freeze
                // permanent helplessness"). The cartridge clears it only on the Game Boy whose own
                // creature attacks, which desyncs a link battle; like pkmn we never clear it.
                foeStored.Status = Status.Freeze;
                break;
            default:
                foeStored.Status = Status.Paralysis;
                ApplyStatusPenalty(foeStored.Status, ref foe.Active.Stats);
                break;
        }

        _log.Write(new StatusEvent(foeIdent, foeStored.Status, StatusReason.None));
    }

    // effects.asm FlinchSideEffect.
    private void FlinchChance(Player player, MoveData move)
    {
        ref Volatiles v = ref GetFoe(player).Active.Volatiles;
        if (v.Substitute)
        {
            return;
        }

        // Yellow, link battles only: the target's recharge is cleared before the roll, so even
        // a failed flinch frees a creature that used Hyper Beam. pkmn clears it only on a flinch.
        v.Recharging = false;

        if (!Rolls.SecondaryChance(this, low: move.Effect == MoveEffect.FlinchChance1))
        {
            return;
        }

        v.Flinch = true;
    }

    private bool IsImmune(CreatureType moveType, ActiveCreature target) =>
        Data.TypeChart.Get(moveType, target.Type1) == Effectiveness.Immune
        || Data.TypeChart.Get(moveType, target.Type2) == Effectiveness.Immune;
}
