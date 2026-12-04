// Using a move: critical hits, damage, accuracy, applying damage. Structure ported from pkmn/engine
// src/lib/gen1/mechanics.zig (`doMove`, `checkCriticalHit`, `calcDamage`, `adjustDamage`,
// `randomizeDamage`, `specialDamage`, `applyDamage`, `checkHit`, `moveHit`; MIT, Copyright (c)
// 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md), cartridge mode only, and checked
// against pokeyellow engine/battle/core.asm (ExecutePlayerMove and the routines it calls).
using Gen1Battle.Data;
using Gen1Battle.Logging;
using Gen1Battle.Rules;
using Gen1Battle.State;

namespace Gen1Battle;

public sealed partial class Battle
{
    /// <summary>Effectiveness of a neutral hit, as <see cref="AdjustDamage"/> returns it (10 × 10).</summary>
    private const int NeutralHit = (int)Effectiveness.Neutral * (int)Effectiveness.Neutral;

    /// <summary>Damage before the +2 is capped here (cartridge MAX_NEUTRAL_DAMAGE − MIN_NEUTRAL_DAMAGE).</summary>
    private const int MaxBaseDamage = 997;

    // core.asm ExecutePlayerMove from PlayerCalcMoveDamage on. The cartridge does crit, damage and
    // then the hit check, and sets up multi-hit moves later.
    private void DoMove(Player player, byte slot, bool auto, ref bool residual)
    {
        Side side = GetSide(player);
        Side foe = GetFoe(player);
        Player foePlayer = player.Foe();

        MoveData move = Data.GetMove(side.LastSelectedMove);
        bool counter = IsTagged(side.LastSelectedMove, MoveTag.Counter);
        bool status = move.Power == 0 && move.Effect != MoveEffect.OHKO;

        bool ohko = false;
        bool immune = false;
        bool mist = false;
        int hits = 1;
        int effectiveness = NeutralHit;

        // SetDamageEffects skip the crit and damage steps.
        if (move.Effect is MoveEffect.SuperFang or MoveEffect.SpecialDamage)
        {
            SpecialDamage(player, move);
            return;
        }

        bool crit = CheckCriticalHit(player, move);

        if (counter)
        {
            CounterDamage(player, move);
            return;
        }

        LastDamage = 0;
        if (!status)
        {
            if (move.Effect == MoveEffect.OHKO)
            {
                // A slower user always fails. 65535 can overflow in the type adjustment below but
                // still knocks out anything.
                ohko = side.Active.Stats.Speed >= foe.Active.Stats.Speed;
                LastDamage = ohko ? ushort.MaxValue : (ushort)0;
            }
            else
            {
                CalcDamage(player, foePlayer, move, crit);
            }

            if (LastDamage == 0)
            {
                immune = true;
                effectiveness = 0;
            }
            else
            {
                effectiveness = AdjustDamage(player, move);
                immune = effectiveness == 0;
            }

            RandomizeDamage();
        }

        bool miss = false;
        if (!status)
        {
            // GLITCH: 0 damage after type adjustment counts as a miss (0 damage glitch).
            bool zero = LastDamage == 0;
            bool missed = !MoveHit(player, move, ref immune, ref mist);
            miss = missed || zero;
        }

        if (move.Effect == MoveEffect.MirrorMove)
        {
            MirrorMove(player, slot, auto, ref residual);
            return;
        }

        if (move.Effect == MoveEffect.Metronome)
        {
            Metronome(player, slot, auto, ref residual);
            return;
        }

        // ResidualEffects2: the effect makes its own hit check.
        if (move.Effect.RunsOnEnd())
        {
            OnEnd(player, move);
            return;
        }

        if (miss)
        {
            Ident foeIdent = ActiveIdent(foePlayer);
            if (move.Effect == MoveEffect.OHKO && side.Active.Stats.Speed < foe.Active.Stats.Speed)
            {
                _log.Write(new ImmuneEvent(foeIdent, ImmuneReason.OHKO));
            }
            else if (immune)
            {
                _log.Write(new ImmuneEvent(foeIdent));
            }
            else if (mist)
            {
                if (!foe.Active.Volatiles.Substitute)
                {
                    _log.Write(new ActivateEvent(foeIdent, ActivateReason.Mist));
                }

                _log.Write(new FailEvent(foeIdent, FailReason.None));
            }
            else
            {
                _log.Write(new LastMissEvent());
                _log.Write(new MissEvent(ActiveIdent(player)));
            }

            if (move.Effect == MoveEffect.JumpKick)
            {
                // Crash damage is meant to be damage / 8, but the damage is always 0 here. GLITCH:
                // if the user has a Substitute, the foe's Substitute (if any) takes the hit instead.
                LastDamage = 1;
                ApplyDamage(player, foePlayer, DamageReason.None);
            }
            else if (move.Effect == MoveEffect.Explode)
            {
                ExplodeEffect(player);
                BuildRage(foePlayer);
            }

            return;
        }

        // The cartridge sets multi-hit moves up after the first hit; doing it here is the same.
        if (move.Effect.IsMultiHit())
        {
            MultiHitEffect(player, move);
            hits = side.Active.Volatiles.Attacks;
        }

        bool nullified = false;
        int hit = 0;
        while (hit < hits)
        {
            if (hit == 0)
            {
                if (crit)
                {
                    _log.Write(new CritEvent(ActiveIdent(foePlayer)));
                }

                if (effectiveness > NeutralHit)
                {
                    _log.Write(new SuperEffectiveEvent(ActiveIdent(foePlayer)));
                }
                else if (effectiveness < NeutralHit)
                {
                    _log.Write(new ResistedEvent(ActiveIdent(foePlayer)));
                }
            }

            if (!status)
            {
                nullified = ApplyDamage(foePlayer, foePlayer, DamageReason.None);
            }

            if (hit == 0 && ohko)
            {
                _log.Write(new OhkoEvent());
            }

            hit++;
            if (foe.Stored.IsFainted)
            {
                break;
            }

            BuildRage(foePlayer);

            // A Substitute breaking ends a multi-hit attack.
            if (nullified)
            {
                break;
            }
        }

        ref Volatiles volatiles = ref side.Active.Volatiles;
        if (volatiles.MultiHit)
        {
            volatiles.MultiHit = false;
            volatiles.Attacks = 0;
            _log.Write(new HitCountEvent(ActiveIdent(foePlayer), (byte)hit));
        }

        // A broken Substitute cancels the rest of the move, "always happen" effects included.
        if (nullified)
        {
            return;
        }

        if (move.Effect.AlwaysHappens())
        {
            AlwaysHappens(player, move);
        }

        if (foe.Stored.IsFainted)
        {
            return;
        }

        if (!move.Effect.IsSpecial())
        {
            // Twineedle's multi-hit part is done; its poison chance is the low one.
            if (move.Effect == MoveEffect.Twineedle)
            {
                PoisonEffect(player, move with { Effect = MoveEffect.PoisonChance1 });
            }
            else if (move.Effect == MoveEffect.Disable)
            {
                DisableEffect(player, move);
            }
            else
            {
                MoveEffectAfterHit(player, move);
            }
        }
    }

    // Effects that happen whenever the move hits (cartridge "AlwaysHappenSideEffects").
    private void AlwaysHappens(Player player, MoveData move)
    {
        switch (move.Effect)
        {
            case MoveEffect.DrainHP:
            case MoveEffect.DreamEater:
                DrainHPEffect(player);
                break;
            case MoveEffect.Explode:
                ExplodeEffect(player);
                break;
            case MoveEffect.PayDay:
                PayDayEffect();
                break;
            case MoveEffect.Rage:
                RageEffect(player);
                break;
            case MoveEffect.Recoil:
                RecoilEffect(player);
                break;
            case MoveEffect.JumpKick:
                break;
            default:
                throw new InvalidOperationException($"Effect {move.Effect} does not always happen.");
        }
    }

    // core.asm HandleCounterMove: double the last damage dealt by either side, if the foe's
    // last move was a damaging Normal or Fighting move.
    private void CounterDamage(Player player, MoveData move)
    {
        Side foe = GetFoe(player);
        Player foePlayer = player.Foe();

        if (LastDamage == 0)
        {
            _log.Write(new FailEvent(ActiveIdent(player), FailReason.None));
            return;
        }

        // The cartridge decides with the foe's last *loaded* move data; `Counterable` stands in for
        // it. That data is stale when the foe's turn ended early, which can desync the two Game Boys.
        // The foe choosing Counter too always makes it fail.
        bool used = foe.LastMove.Counterable && !IsTagged(foe.LastSelectedMove, MoveTag.Counter);
        MoveData? selected = foe.LastSelectedMove is 0 or Side.SkipTurnMove ? null : Data.GetMove(foe.LastSelectedMove);
        bool counterable = selected is not null && selected.Power > 0 && !IsTagged(selected.Id, MoveTag.Counter)
            && selected.Type is CreatureType.Normal or CreatureType.Fighting;

        if (used != counterable)
        {
            Report(player, FatalGlitch.CounterDesync);
        }

        // The user's own Game Boy looks at the move the foe used.
        if (!used)
        {
            _log.Write(new FailEvent(ActiveIdent(player), FailReason.None));
            return;
        }

        LastDamage = (ushort)Math.Min(LastDamage * 2, ushort.MaxValue);

        if (!CheckHit(player, move))
        {
            return;
        }

        ApplyDamage(foePlayer, foePlayer, DamageReason.None);
        if (!foe.Stored.IsFainted)
        {
            BuildRage(foePlayer);
        }
    }

    // core.asm MirrorMoveCopyMove: uses the foe's last used move.
    private void MirrorMove(Player player, byte slot, bool auto, ref bool residual)
    {
        Side side = GetSide(player);
        Side foe = GetFoe(player);
        byte mirrorMove = side.LastSelectedMove;

        side.LastSelectedMove = foe.LastUsedMove;
        if (foe.LastUsedMove == 0 || Data.GetMove(foe.LastUsedMove).Effect == MoveEffect.MirrorMove)
        {
            _log.Write(new FailEvent(ActiveIdent(player), FailReason.None));
            return;
        }

        IncrementPP(side, slot);
        if (!CanMove(player, slot, auto, skipPP: false, from: mirrorMove, ref residual))
        {
            return;
        }

        DoMove(player, slot, auto, ref residual);
    }

    // core.asm MetronomePickMove: uses a random move.
    private void Metronome(Player player, byte slot, bool auto, ref bool residual)
    {
        Side side = GetSide(player);
        byte metronome = side.LastSelectedMove;

        side.LastSelectedMove = Rolls.Metronome(this);
        IncrementPP(side, slot);
        if (!CanMove(player, slot, auto, skipPP: false, from: metronome, ref residual))
        {
            return;
        }

        DoMove(player, slot, auto, ref residual);
    }

    // ResidualEffects2 (cartridge: run after the hit check, instead of damage).
    private void OnEnd(Player player, MoveData move)
    {
        switch (move.Effect)
        {
            case MoveEffect.Bide:
                BideEffect(player);
                break;
            case MoveEffect.AttackUp1:
            case MoveEffect.AttackUp2:
            case MoveEffect.DefenseUp1:
            case MoveEffect.DefenseUp2:
            case MoveEffect.EvasionUp1:
            case MoveEffect.SpecialUp1:
            case MoveEffect.SpecialUp2:
            case MoveEffect.SpeedUp2:
                Boost(player, move.Effect);
                break;
            case MoveEffect.AccuracyDown1:
            case MoveEffect.AttackDown1:
            case MoveEffect.DefenseDown1:
            case MoveEffect.DefenseDown2:
            case MoveEffect.SpeedDown1:
                Unboost(player, move);
                break;
            case MoveEffect.Sleep:
                SleepEffect(player, move);
                break;
            default:
                throw new InvalidOperationException($"Effect {move.Effect} does not run after the hit check.");
        }
    }

    // Secondary effects that need the target to survive (cartridge: the effect pointer after damage).
    private void MoveEffectAfterHit(Player player, MoveData move)
    {
        switch (move.Effect)
        {
            case MoveEffect.None:
            case MoveEffect.HighCritical:
                return;
            case MoveEffect.BurnChance1:
            case MoveEffect.BurnChance2:
            case MoveEffect.FreezeChance:
            case MoveEffect.ParalyzeChance1:
            case MoveEffect.ParalyzeChance2:
                FreezeBurnParalyzeChance(player, move);
                return;
            case MoveEffect.ConfusionChance:
                ConfusionEffect(player, move);
                return;
            case MoveEffect.FlinchChance1:
            case MoveEffect.FlinchChance2:
                FlinchChance(player, move);
                return;
            case MoveEffect.PoisonChance1:
            case MoveEffect.PoisonChance2:
                PoisonEffect(player, move);
                return;
            case MoveEffect.AttackDownChance:
            case MoveEffect.DefenseDownChance:
            case MoveEffect.SpeedDownChance:
            case MoveEffect.SpecialDownChance:
                Unboost(player, move);
                return;
            case MoveEffect.HyperBeam:
                HyperBeamEffect(player);
                return;
            default:
                throw new InvalidOperationException($"Effect {move.Effect} is not a secondary effect.");
        }
    }

    // core.asm CriticalHitTest.
    private bool CheckCriticalHit(Player player, MoveData move)
    {
        // CriticalHitTest returns before rolling when the move's power is 0. pkmn rolls here
        // anyway; we follow pokeyellow (see docs/mechanics.md).
        if (move.Power == 0)
        {
            return false;
        }

        ActiveCreature active = GetSide(player).Active;

        // The active species (Transform changes it), base Speed / 2.
        int rate = active.Species!.BaseStats.Speed / 2;

        // GLITCH: Focus Energy halves the rate instead of doubling it.
        rate = active.Volatiles.FocusEnergy ? rate / 2 : Math.Min(rate * 2, 255);
        rate = move.Effect == MoveEffect.HighCritical ? Math.Min(rate * 4, 255) : rate / 2;

        return Rolls.CriticalHit(this, (byte)rate);
    }

    // core.asm GetDamageVarsForPlayerAttack + CalculateDamage.
    private void CalcDamage(Player player, Player targetPlayer, MoveData move, bool crit)
    {
        Side side = GetSide(player);
        Side target = GetSide(targetPlayer);
        bool special = move.Type.IsSpecial();

        int atk = Attack(side, crit, special);
        int def = Defense(target, crit, special);

        if (atk > 255 || def > 255)
        {
            atk = Math.Max((atk / 4) & 255, 1);

            // GLITCH: Defense is not raised to at least 1 and can be 0.
            def = (def / 4) & 255;
        }

        int level = side.Stored.Level * (crit ? 2 : 1);

        if (move.Effect == MoveEffect.Explode)
        {
            def = Math.Max(def / 2, 1);
        }

        if (def == 0)
        {
            Report(player, FatalGlitch.DivisionByZero);
            def = 1;
        }

        int d = (level * 2 / 5) + 2;
        d *= move.Power;
        d *= atk;
        d /= def;
        d /= 50;
        d = Math.Min(MaxBaseDamage, d) + 2;

        LastDamage = (ushort)d;
    }

    // A critical hit uses the unmodified stats of both sides and ignores Reflect / Light Screen.
    private static int Attack(Side side, bool crit, bool special)
    {
        Stats stats = crit ? side.Stored.Stats : side.Active.Stats;
        return special ? stats.Special : stats.Attack;
    }

    private static int Defense(Side target, bool crit, bool special)
    {
        if (crit)
        {
            Stats stored = target.Stored.Stats;
            return special ? stored.Special : stored.Defense;
        }

        ActiveCreature active = target.Active;

        // GLITCH: the doubled stat is not capped at 999.
        return special
            ? active.Stats.Special * (active.Volatiles.LightScreen ? 2 : 1)
            : active.Stats.Defense * (active.Volatiles.Reflect ? 2 : 1);
    }

    // core.asm AdjustDamageForMoveType. Returns the effectiveness ×100 (0 = immune, 100 = neutral).
    private int AdjustDamage(Player player, MoveData move)
    {
        ActiveCreature attacker = GetSide(player).Active;
        ActiveCreature defender = GetFoe(player).Active;
        CreatureType t1 = defender.Type1;
        CreatureType t2 = defender.Type2;

        int d = LastDamage;
        if (attacker.HasType(move.Type))
        {
            d = (d + (d / 2)) & 0xFFFF;
        }

        // The cartridge walks the type chart in table order and applies every pair that matches
        // either of the defender's types. With one super effective and one resisted type the
        // order changes the rounding ("type precedence"). A single-type creature has both types
        // equal, so its pair matches once.
        foreach (TypeMatchup m in Data.TypeChart.Matchups)
        {
            if (m.Attacker == move.Type && (m.Defender == t1 || m.Defender == t2))
            {
                d = (d * (int)m.Effectiveness / 10) & 0xFFFF;
            }
        }

        LastDamage = (ushort)d;

        int eff1 = (int)Data.TypeChart.Get(move.Type, t1);
        int eff2 = (int)Data.TypeChart.Get(move.Type, t2);
        return t1 == t2 ? eff1 * (int)Effectiveness.Neutral : eff1 * eff2;
    }

    // core.asm RandomizeDamage: damage × (217..255) / 255, only when damage is at least 2.
    private void RandomizeDamage()
    {
        if (LastDamage <= 1)
        {
            return;
        }

        byte random = Rolls.Damage(this);
        LastDamage = (ushort)(LastDamage * random / 255);
    }

    // core.asm ApplyAttackToEnemyPokemon for Super Fang and SPECIAL_DAMAGE_EFFECT moves.
    // The cartridge runs the hit check first and computes the damage when applying it.
    private void SpecialDamage(Player player, MoveData move)
    {
        Side side = GetSide(player);
        Side foe = GetFoe(player);
        Player foePlayer = player.Foe();

        if (!CheckHit(player, move))
        {
            return;
        }

        if (move.Effect == MoveEffect.SuperFang)
        {
            LastDamage = (ushort)Math.Max(foe.Stored.Hp / 2, 1);
        }
        else
        {
            switch (move.Tag)
            {
                case MoveTag.SeismicToss:
                case MoveTag.NightShade:
                    LastDamage = side.Stored.Level;
                    break;
                case MoveTag.SonicBoom:
                    LastDamage = 20;
                    break;
                case MoveTag.DragonRage:
                    LastDamage = 40;
                    break;
                case MoveTag.Psywave:
                    LastDamage = PsywaveDamage(player);
                    break;
                default:
                    throw new InvalidOperationException($"Move '{move.Name}' has effect SpecialDamage but no set-damage tag.");
            }
        }

        ApplyDamage(foePlayer, foePlayer, DamageReason.None);
        if (!foe.Stored.IsFainted)
        {
            BuildRage(foePlayer);
        }
    }

    private byte PsywaveDamage(Player player)
    {
        int max = GetSide(player).Stored.Level * 3 / 2;
        if (max <= 1)
        {
            Report(player, FatalGlitch.PsywaveFreeze);
            return 1;
        }

        byte damage = Rolls.Psywave(this, (byte)max);
        if (damage == 0)
        {
            Report(player, FatalGlitch.PsywaveDesync);

            // The user's own Game Boy rolls again.
            while (damage == 0)
            {
                damage = Rolls.Psywave(this, (byte)max);
            }
        }

        return damage;
    }

    /// <summary>
    /// Takes <see cref="LastDamage"/> (capped at the target's HP) from the target. Returns true if a
    /// Substitute broke instead.
    /// </summary>
    private bool ApplyDamage(Player targetPlayer, Player subPlayer, DamageReason reason)
    {
        Check(LastDamage != 0, "applying 0 damage");
        Side target = GetSide(targetPlayer);

        // GLITCH: Substitute + Confusion glitch. The cartridge checks the target's Substitute but
        // damages the Substitute of subPlayer, which is not always the same side (confusion self-hit,
        // Jump Kick crash) and may not have one at all.
        if (target.Active.Volatiles.Substitute)
        {
            ref Volatiles subbed = ref GetSide(subPlayer).Active.Volatiles;
            if (!subbed.Substitute)
            {
                return false;
            }

            // LastDamage is not lowered to the HP the Substitute had.
            if (LastDamage >= subbed.SubstituteHp)
            {
                subbed.SubstituteHp = 0;
                subbed.Substitute = false;
                _log.Write(new EndEvent(ActiveIdent(subPlayer), EndReason.Substitute));
                return true;
            }

            subbed.SubstituteHp -= (byte)LastDamage;
            _log.Write(new ActivateEvent(ActiveIdent(subPlayer), ActivateReason.Substitute));
            return false;
        }

        Creature stored = target.Stored;
        if (LastDamage > stored.Hp)
        {
            LastDamage = stored.Hp;
        }

        stored.Hp -= LastDamage;
        _log.Write(new DamageEvent(ActiveIdent(targetPlayer), stored.Hp, stored.Stats.Hp, stored.Status, reason));
        return false;
    }

    // core.asm HandleBuildingRage.
    private void BuildRage(Player who)
    {
        ActiveCreature active = GetSide(who).Active;
        if (active.Volatiles.Rage && active.Boosts.Attack < 6)
        {
            Boost(who, MoveEffect.Rage);
        }
    }

    // MoveHitTest for moves that check accuracy on their own and log the miss themselves.
    private bool CheckHit(Player player, MoveData move)
    {
        bool immune = false;
        bool mist = false;
        if (MoveHit(player, move, ref immune, ref mist))
        {
            return true;
        }

        Check(!immune, "immune in CheckHit");
        if (mist)
        {
            Ident foeIdent = ActiveIdent(player.Foe());
            _log.Write(new ActivateEvent(foeIdent, ActivateReason.Mist));
            _log.Write(new FailEvent(foeIdent, FailReason.None));
        }
        else
        {
            _log.Write(new LastMissEvent());
            _log.Write(new MissEvent(ActiveIdent(player)));
        }

        return false;
    }

    // core.asm MoveHitTest + CalcHitChance.
    private bool MoveHit(Player player, MoveData move, ref bool immune, ref bool mist)
    {
        Side side = GetSide(player);
        Side foe = GetFoe(player);
        ref Volatiles volatiles = ref side.Active.Volatiles;
        Check(!volatiles.Bide, "Bide in the hit check");

        bool miss;
        if (move.Effect == MoveEffect.DreamEater && !Status.IsAsleep(foe.Stored.Status))
        {
            immune = true;
            miss = true;
        }
        else if (move.Effect == MoveEffect.Swift)
        {
            return true;
        }
        else if (foe.Active.Volatiles.Invulnerable)
        {
            miss = true;
        }
        else if (foe.Active.Volatiles.Mist && move.Effect.IsStatDown())
        {
            // Conversion, Haze, Light Screen and Reflect are in the cartridge's Mist range but
            // never call MoveHitTest.
            mist = true;
            miss = true;
        }
        else if (volatiles.XAccuracy)
        {
            return true;
        }
        else
        {
            // GLITCH: Thrash / Petal Dance / Rage reuse the accuracy stored on their first turn,
            // which already has the stat stages applied.
            bool overwrite = move.Effect is MoveEffect.Rage or MoveEffect.Thrashing;
            int accuracy = overwrite && volatiles.State > 0 ? volatiles.State : move.Accuracy;
            accuracy = StatStages.Apply(accuracy, side.Active.Boosts.Accuracy);
            accuracy = StatStages.Apply(accuracy, -foe.Active.Boosts.Evasion);
            accuracy = Math.Clamp(accuracy, 1, 255);
            if (overwrite)
            {
                volatiles.State = (ushort)accuracy;
            }

            // GLITCH: the 1/256 miss.
            miss = !Rolls.Hit(this, (byte)accuracy);
        }

        if (!miss)
        {
            return true;
        }

        LastDamage = 0;
        volatiles.Binding = false;
        return false;
    }
}

internal static class CreatureTypeExtensions
{
    /// <summary>Fire and every type after it use the Special stat.</summary>
    public static bool IsSpecial(this CreatureType type) => type >= CreatureType.Fire;
}
