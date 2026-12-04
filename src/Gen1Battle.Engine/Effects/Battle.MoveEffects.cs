// Move effects. Ported from pkmn/engine
// src/lib/gen1/mechanics.zig (`Effects.*`, `clearVolatiles`; MIT, Copyright (c) 2021-2026 pkmn
// contributors; see THIRD_PARTY_NOTICES.md), cartridge mode only, and checked against pokeyellow
// engine/battle/effects.asm and engine/battle/move_effects/*.asm.
using Gen1Battle.Data;
using Gen1Battle.Logging;
using Gen1Battle.Rules;
using Gen1Battle.State;

namespace Gen1Battle;

public sealed partial class Battle
{
    // effects.asm BideEffect.
    private void BideEffect(Player player)
    {
        ref Volatiles v = ref GetSide(player).Active.Volatiles;
        Check(!v.Thrashing && !v.Rage, "Bide while thrashing or raging");
        v.Bide = true;
        v.State = 0;
        v.Attacks = Rolls.AttackingDuration(this);
        _log.Write(new StartEvent(ActiveIdent(player), StartReason.Bide));
    }

    // effects.asm ChargeEffect: the first turn of a two-turn move. Fly (by effect) and Dig
    // (by move id) also make the user invulnerable.
    private void ChargeEffect(Player player)
    {
        Side side = GetSide(player);
        ref Volatiles v = ref side.Active.Volatiles;
        v.Charging = true;
        MoveData move = Data.GetMove(side.LastSelectedMove);
        if (move.Effect == MoveEffect.Fly || move.Tag == MoveTag.Dig)
        {
            v.Invulnerable = true;
        }

        _log.Write(new LastStillEvent());
        _log.Write(new PrepareEvent(ActiveIdent(player), side.LastSelectedMove));
    }

    // move_effects/conversion.asm ConversionEffect_: the user takes the target's types.
    private void ConversionEffect(Player player)
    {
        ActiveCreature foe = GetFoe(player).Active;
        if (foe.Volatiles.Invulnerable)
        {
            _log.Write(new LastMissEvent());
            _log.Write(new MissEvent(ActiveIdent(player)));
            return;
        }

        ActiveCreature active = GetSide(player).Active;
        active.Type1 = foe.Type1;
        active.Type2 = foe.Type2;
        _log.Write(new StartEvent(ActiveIdent(player), StartReason.TypeChange, (byte)foe.Type1, (byte)foe.Type2, ActiveIdent(player.Foe())));
    }

    // effects.asm DisableEffect. Remembers the slot (for move selection) and the move id (for
    // the "tried to use a disabled move" check), like the cartridge.
    private BattleResult? DisableEffect(Player player, MoveData move)
    {
        ActiveCreature foe = GetFoe(player).Active;
        ref Volatiles v = ref foe.Volatiles;
        Ident foeIdent = ActiveIdent(player.Foe());

        if (!CheckHit(player, move))
        {
            return null;
        }

        if (v.DisabledSlot != 0)
        {
            _log.Write(new FailEvent(foeIdent, FailReason.None));
            return null;
        }

        int n = 0;
        bool error = true;
        foreach (MoveSlot m in foe.Moves)
        {
            if (m.PP > 0)
            {
                n++;
                if (!m.IsEmpty)
                {
                    error = false;
                }
            }
        }

        // The cartridge treats this as a miss.
        if (n == 0)
        {
            _log.Write(new FailEvent(foeIdent, FailReason.None));
            return null;
        }

        // GLITCH: Transform + Mirror Move / Metronome PP softlock. Only empty slots have PP, so the
        // cartridge loops forever looking for a slot to disable.
        if (error)
        {
            return BattleResult.Error;
        }

        v.DisabledSlot = Rolls.MoveSlot(this, foe.Moves, checkPP: true);
        v.DisableTurns = Rolls.DisableDuration(this);
        v.DisabledMove = foe.Moves[v.DisabledSlot - 1].Id;
        _log.Write(new StartEvent(foeIdent, StartReason.Disable, v.DisabledMove));
        return null;
    }

    // move_effects/drain_hp.asm DrainHPEffect_: heals half the damage dealt (at least 1).
    private void DrainHPEffect(Player player)
    {
        Creature stored = GetSide(player).Stored;
        ushort drain = (ushort)Math.Max(LastDamage / 2, 1);
        LastDamage = drain;

        if (stored.Hp == stored.Stats.Hp)
        {
            return;
        }

        stored.Hp = (ushort)Math.Min(stored.Stats.Hp, stored.Hp + drain);
        _log.Write(new HealEvent(ActiveIdent(player), stored.Hp, stored.Stats.Hp, stored.Status, HealReason.Drain, ActiveIdent(player.Foe())));
    }

    // effects.asm ExplodeEffect: the user faints, hit or miss.
    private void ExplodeEffect(Player player)
    {
        Side side = GetSide(player);
        side.Stored.Hp = 0;
        side.Stored.Status = Status.None;
        side.Active.Volatiles.LeechSeed = false;
    }

    // move_effects/focus_energy.asm FocusEnergyEffect_.
    private void FocusEnergyEffect(Player player)
    {
        ref Volatiles v = ref GetSide(player).Active.Volatiles;
        if (v.FocusEnergy)
        {
            return;
        }

        v.FocusEnergy = true;
        _log.Write(new StartEvent(ActiveIdent(player), StartReason.FocusEnergy));
    }

    // move_effects/haze.asm HazeEffect_. Resets both sides' stages and stats, cures only the
    // target's status, and clears most volatiles on both sides.
    private void HazeEffect(Player player)
    {
        Side side = GetSide(player);
        Side foe = GetFoe(player);
        Creature foeStored = foe.Stored;
        Ident foeIdent = ActiveIdent(player.Foe());

        side.Active.Boosts = default;
        foe.Active.Boosts = default;

        // GLITCH: the stats are restored from the stored ones, which undoes burn / paralysis
        // penalties (and a Transform's copied stats).
        side.Active.Stats = side.Stored.Stats;
        foe.Active.Stats = foeStored.Stats;

        _log.Write(new ActivateEvent(ActiveIdent(player), ActivateReason.Haze));
        _log.Write(new ClearAllBoostEvent());

        if (foeStored.Status != Status.None)
        {
            // A creature thawed or woken by Haze that has not moved yet loses its turn.
            if (Status.IsFrozen(foeStored.Status) || Status.IsAsleep(foeStored.Status))
            {
                foe.LastSelectedMove = Side.SkipTurnMove;
            }

            _log.Write(new CureStatusEvent(foeIdent, foeStored.Status, CureStatusReason.Silent));
            foeStored.Status = Status.None;
        }

        ClearVolatiles(player);
        ClearVolatiles(player.Foe());
    }

    // move_effects/heal.asm HealEffect_: Recover / Softboiled heal half; Rest heals fully
    // and sleeps for 2 turns (the Toxic counter is kept).
    private void HealEffect(Player player)
    {
        Side side = GetSide(player);
        Creature stored = side.Stored;
        Ident ident = ActiveIdent(player);

        // GLITCH: HP recovery move failure. The cartridge ignores the high byte when it compares, so
        // the move fails when max HP is 255 or 511 more than current HP.
        int delta = stored.Stats.Hp - stored.Hp;
        if (delta == 0 || ((delta & 255) == 255 && stored.Hp % 256 != 0))
        {
            _log.Write(new FailEvent(ident, FailReason.None));
            return;
        }

        bool rest = IsTagged(side.LastSelectedMove, MoveTag.Rest);
        if (rest)
        {
            stored.Status = Status.Sleep(2);
            _log.Write(new StatusEvent(ident, stored.Status, StatusReason.From, side.LastSelectedMove));
            stored.Hp = stored.Stats.Hp;
        }
        else
        {
            stored.Hp = (ushort)Math.Min(stored.Stats.Hp, stored.Hp + (stored.Stats.Hp / 2));
        }

        _log.Write(new HealEvent(ident, stored.Hp, stored.Stats.Hp, stored.Status, rest ? HealReason.Silent : HealReason.None));
    }

    // effects.asm HyperBeamEffect: set only when the target survives and no Substitute broke.
    private void HyperBeamEffect(Player player)
    {
        GetSide(player).Active.Volatiles.Recharging = true;
        _log.Write(new MustRechargeEvent(ActiveIdent(player)));
    }

    // move_effects/leech_seed.asm LeechSeedEffect_.
    private void LeechSeedEffect(Player player, MoveData move)
    {
        ActiveCreature foe = GetFoe(player).Active;
        if (!CheckHit(player, move))
        {
            return;
        }

        if (foe.HasType(CreatureType.Grass) || foe.Volatiles.LeechSeed)
        {
            _log.Write(new LastMissEvent());
            _log.Write(new MissEvent(ActiveIdent(player)));
            return;
        }

        foe.Volatiles.LeechSeed = true;
        _log.Write(new StartEvent(ActiveIdent(player.Foe()), StartReason.LeechSeed));
    }

    // move_effects/reflect_light_screen.asm.
    private void LightScreenEffect(Player player)
    {
        ref Volatiles v = ref GetSide(player).Active.Volatiles;
        Ident ident = ActiveIdent(player);
        if (v.LightScreen)
        {
            _log.Write(new FailEvent(ident, FailReason.None));
            return;
        }

        v.LightScreen = true;
        _log.Write(new StartEvent(ident, StartReason.LightScreen));
    }

    private void ReflectEffect(Player player)
    {
        ref Volatiles v = ref GetSide(player).Active.Volatiles;
        Ident ident = ActiveIdent(player);
        if (v.Reflect)
        {
            _log.Write(new FailEvent(ident, FailReason.None));
            return;
        }

        v.Reflect = true;
        _log.Write(new StartEvent(ident, StartReason.Reflect));
    }

    // effects.asm MimicEffect: replaces the move in the slot that was used (Mimic's, or that
    // of the Metronome / Mirror Move that called it) with a random move of the target. PP is kept.
    private void MimicEffect(Player player, MoveData move, byte slot)
    {
        ActiveCreature active = GetSide(player).Active;
        if (!CheckHit(player, move))
        {
            return;
        }

        byte from = Rolls.MoveSlot(this, GetFoe(player).Active.Moves, checkPP: false);
        active.Moves[slot - 1].Id = GetFoe(player).Active.Moves[from - 1].Id;
        _log.Write(new StartEvent(ActiveIdent(player), StartReason.Mimic, active.Moves[slot - 1].Id));
    }

    // move_effects/mist.asm MistEffect_.
    private void MistEffect(Player player)
    {
        ref Volatiles v = ref GetSide(player).Active.Volatiles;
        if (v.Mist)
        {
            return;
        }

        v.Mist = true;
        _log.Write(new StartEvent(ActiveIdent(player), StartReason.Mist));
    }

    // effects.asm TwoToFiveAttacksEffect. The cartridge sets this up after the first hit;
    // like pkmn we do it before the damage loop, which is the same.
    private void MultiHitEffect(Player player, MoveData move)
    {
        ref Volatiles v = ref GetSide(player).Active.Volatiles;
        Check(!v.MultiHit, "multi-hit already running");
        v.MultiHit = true;
        v.Attacks = move.Effect == MoveEffect.MultiHit ? Rolls.Distribution(this) : (byte)2;
    }

    // move_effects/pay_day.asm PayDayEffect_: coins only matter outside link battles.
    private void PayDayEffect() => _log.Write(new FieldActivateEvent());

    // effects.asm RageEffect.
    private void RageEffect(Player player)
    {
        ref Volatiles v = ref GetSide(player).Active.Volatiles;
        Check(!v.Bide, "Rage while using Bide");
        v.Rage = true;
    }

    // move_effects/recoil.asm RecoilEffect_: a quarter of the damage dealt (half for
    // Struggle), at least 1. The user can faint from it.
    private void RecoilEffect(Player player)
    {
        Side side = GetSide(player);
        Creature stored = side.Stored;
        Check(LastDamage > 0, "recoil after 0 damage");

        int divisor = IsTagged(side.LastSelectedMove, MoveTag.Struggle) ? 2 : 4;
        int damage = Math.Max(LastDamage / divisor, 1);
        stored.Hp = (ushort)Math.Max(stored.Hp - damage, 0);
        _log.Write(new DamageEvent(ActiveIdent(player), stored.Hp, stored.Stats.Hp, stored.Status, DamageReason.RecoilOf, ActiveIdent(player.Foe())));
    }

    // effects.asm SplashEffect: nothing happens.
    private void SplashEffect(Player player) =>
        _log.Write(new ActivateEvent(ActiveIdent(player), ActivateReason.Splash));

    // move_effects/substitute.asm SubstituteEffect_.
    private void SubstituteEffect(Player player)
    {
        Side side = GetSide(player);
        Creature stored = side.Stored;
        ref Volatiles v = ref side.Active.Volatiles;
        Ident ident = ActiveIdent(player);

        if (v.Substitute)
        {
            _log.Write(new FailEvent(ident, FailReason.Substitute));
            return;
        }

        // 0 if max HP is 3 or less: the user gets a 1 HP Substitute for free.
        byte hp = (byte)(stored.Stats.Hp / 4);
        if (stored.Hp < hp)
        {
            _log.Write(new FailEvent(ident, FailReason.Weak));
            return;
        }

        // GLITCH: the check above is not '<=', so the user can be left with 0 HP (it faints later).
        stored.Hp -= hp;
        v.SubstituteHp = (byte)(hp + 1);
        v.Substitute = true;
        _log.Write(new StartEvent(ident, StartReason.Substitute));
        if (hp > 0)
        {
            _log.Write(new DamageEvent(ident, stored.Hp, stored.Stats.Hp, stored.Status, DamageReason.None));
        }
    }

    // effects.asm SwitchAndTeleportEffect: always fails in a link battle, with no roll.
    private void SwitchAndTeleportEffect(Player player)
    {
        _log.Write(new FailEvent(ActiveIdent(player), FailReason.None));
        _log.Write(new LastStillEvent());
    }

    // effects.asm ThrashPetalDanceEffect. Rolled before the damage and hit checks.
    private void ThrashingEffect(Player player)
    {
        ref Volatiles v = ref GetSide(player).Active.Volatiles;
        Check(!v.Thrashing && !v.Bide, "Thrash while thrashing or using Bide");
        v.Thrashing = true;
        v.Attacks = Rolls.AttackingDuration(this);
    }

    // move_effects/transform.asm TransformEffect_. HP is not copied; each move gets 5 PP.
    private void TransformEffect(Player player)
    {
        ActiveCreature active = GetSide(player).Active;
        ActiveCreature foe = GetFoe(player).Active;
        Ident foeIdent = ActiveIdent(player.Foe());

        active.Volatiles.Transform = true;

        // The foe may itself be transformed.
        active.Volatiles.TransformTarget = foe.Volatiles.TransformTarget.IsNone ? foeIdent : foe.Volatiles.TransformTarget;

        ref Stats stats = ref active.Stats;
        stats.Attack = foe.Stats.Attack;
        stats.Defense = foe.Stats.Defense;
        stats.Speed = foe.Stats.Speed;
        stats.Special = foe.Stats.Special;

        active.Species = foe.Species;
        active.Type1 = foe.Type1;
        active.Type2 = foe.Type2;
        active.Boosts = foe.Boosts;
        for (int i = 0; i < 4; i++)
        {
            byte id = foe.Moves[i].Id;
            active.Moves[i] = new MoveSlot(id, id != 0 ? (byte)5 : (byte)0);
        }

        _log.Write(new TransformEvent(ActiveIdent(player), foeIdent));
    }

    // effects.asm TrappingEffect. Rolled before the damage and hit checks; clears the
    // target's recharge even if the move then misses (Hyper Beam automatic selection glitch).
    private void BindingEffect(Player player)
    {
        ref Volatiles v = ref GetSide(player).Active.Volatiles;
        if (v.Binding)
        {
            return;
        }

        v.Binding = true;
        GetFoe(player).Active.Volatiles.Recharging = false;
        v.Attacks = (byte)(Rolls.Distribution(this) - 1);
    }

    // move_effects/haze.asm: the volatiles Haze clears. The confusion and Toxic counters are left
    // as they are.
    private void ClearVolatiles(Player who)
    {
        ref Volatiles v = ref GetSide(who).Active.Volatiles;
        Ident ident = ActiveIdent(who);

        if (v.DisabledSlot != 0)
        {
            v.DisabledSlot = 0;
            v.DisabledMove = 0;
            v.DisableTurns = 0;
            _log.Write(new EndEvent(ident, EndReason.DisableSilent));
        }

        if (v.Confusion)
        {
            v.Confusion = false;
            _log.Write(new EndEvent(ident, EndReason.ConfusionSilent));
        }

        if (v.XAccuracy)
        {
            v.XAccuracy = false;
            _log.Write(new EndEvent(ident, EndReason.XAccuracySilent));
        }

        if (v.Mist)
        {
            v.Mist = false;
            _log.Write(new EndEvent(ident, EndReason.MistSilent));
        }

        if (v.FocusEnergy)
        {
            v.FocusEnergy = false;
            _log.Write(new EndEvent(ident, EndReason.FocusEnergySilent));
        }

        if (v.LeechSeed)
        {
            v.LeechSeed = false;
            _log.Write(new EndEvent(ident, EndReason.LeechSeedSilent));
        }

        v.Toxic = false;

        if (v.LightScreen)
        {
            v.LightScreen = false;
            _log.Write(new EndEvent(ident, EndReason.LightScreenSilent));
        }

        if (v.Reflect)
        {
            v.Reflect = false;
            _log.Write(new EndEvent(ident, EndReason.ReflectSilent));
        }
    }
}
