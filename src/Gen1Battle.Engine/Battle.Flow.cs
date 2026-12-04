// Turn flow. Structure ported from pkmn/engine src/lib/gen1/mechanics.zig (MIT, Copyright (c)
// 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md), cartridge mode only, and checked
// against pokeyellow engine/battle/core.asm (MainInBattleLoop and the routines it calls).
//
using Gen1Battle.Data;
using Gen1Battle.Logging;
using Gen1Battle.Rules;
using Gen1Battle.State;

namespace Gen1Battle;

public sealed partial class Battle
{
    private enum BeforeMoveResult
    {
        Ok,
        Done,

        /// <summary>Use the move without the "can move" step (Thrash continuation).</summary>
        SkipCan,

        /// <summary>Use the move without deducting PP (Rage continuation).</summary>
        SkipPP,
    }

    /// <summary>Confusion's self-hit: a typeless (physical) 40-power hit (core.asm HandleSelfConfusionDamage).</summary>
    private static readonly MoveData ConfusionHit =
        new(0, "(confusion)", MoveEffect.None, 40, CreatureType.Normal, 100, 1, MoveTag.None, MoveTarget.Self);

    private BattleResult DoUpdate(Choice c1, Choice c2)
    {
        // Idling works like using an item that does nothing.
        c1 = c1.Type == ChoiceType.Idle ? ItemAlreadyUsed : c1;
        c2 = c2.Type == ChoiceType.Idle ? ItemAlreadyUsed : c2;

        bool skip1 = false;
        bool skip2 = false;

        SelectMove(Player.P1, c1, c2, ref skip1);
        SelectMove(Player.P2, c2, c1, ref skip2);

        // A trapping move continues when the target switches out, but the switch clears Binding first.
        bool rewrap1 = GetSide(Player.P1).Active.Volatiles.Binding && c2.Type == ChoiceType.Switch;
        bool rewrap2 = GetSide(Player.P2).Active.Volatiles.Binding && c1.Type == ChoiceType.Switch;

        if (c1.Type == ChoiceType.Item || c2.Type == ChoiceType.Item)
        {
            UseItems(ref c1, ref c2);
        }

        BattleResult? result = TurnOrder(c1, c2) == Player.P1
            ? DoTurn(Player.P1, c1, rewrap1, skip1, Player.P2, c2, rewrap2, skip2)
            : DoTurn(Player.P2, c2, rewrap2, skip2, Player.P1, c1, rewrap1, skip1);
        if (result is { } r)
        {
            return r;
        }

        foreach (Side side in _sides)
        {
            ref Volatiles v = ref side.Active.Volatiles;
            if (v.Attacks == 0)
            {
                v.Binding = false;
            }
        }

        return EndTurn();
    }

    // core.asm StartBattle: each side sends out its first creature with HP left.
    private BattleResult Start()
    {
        byte p1Slot = GetSide(Player.P1).FindFirstAlive();
        if (p1Slot == 0)
        {
            return GetSide(Player.P2).FindFirstAlive() == 0 ? BattleResult.Tie : BattleResult.Lose;
        }

        byte p2Slot = GetSide(Player.P2).FindFirstAlive();
        if (p2Slot == 0)
        {
            return BattleResult.Win;
        }

        SwitchIn(Player.P1, p1Slot, initial: true);
        SwitchIn(Player.P2, p2Slot, initial: true);
        return EndTurn();
    }

    private void SelectMove(Player player, Choice choice, Choice foeChoice, ref bool skipTurn)
    {
        if (choice.Type == ChoiceType.Pass)
        {
            return;
        }

        Side side = GetSide(player);
        ref Volatiles volatiles = ref side.Active.Volatiles;
        Creature stored = side.Stored;

        // Pre-battle menu.
        if (volatiles.Recharging || volatiles.Rage)
        {
            return;
        }

        volatiles.Flinch = false;
        if (volatiles.Thrashing || volatiles.Charging)
        {
            return;
        }

        // Battle menu.
        if (choice.Type is ChoiceType.Switch or ChoiceType.Item)
        {
            return;
        }

        // Pre-move select.
        if (Status.IsFrozen(stored.Status) || Status.IsAsleep(stored.Status) || volatiles.Bide)
        {
            return;
        }

        if (volatiles.Binding)
        {
            // GLITCH: Partial trapping move Mirror Move link battle glitch. The user's own Game Boy goes
            // on with the trapping move; the other one uses Mirror Move again.
            if (foeChoice.Type == ChoiceType.Switch)
            {
                MoveData last = Data.GetMove(side.Active.Moves[side.LastMove.Index - 1].Id);
                if (last.Effect == MoveEffect.Metronome)
                {
                    side.LastSelectedMove = last.Id;
                }

                if (last.Effect == MoveEffect.MirrorMove)
                {
                    Report(player, FatalGlitch.MirrorMoveDesync);
                }
            }

            return;
        }

        if (GetFoe(player).Active.Volatiles.Binding)
        {
            skipTurn = true;
            side.LastSelectedMove = Side.SkipTurnMove;
            return;
        }

        // Move select.
        volatiles.State = 0;
        SaveMove(player, choice);
    }

    private void SaveMove(Player player, Choice choice)
    {
        Side side = GetSide(player);
        if (choice.Data == 0)
        {
            // GLITCH: Transform + Mirror Move / Metronome PP softlock. An empty slot that got PP back
            // (see IncrementPP) stops the cartridge from offering Struggle, and no move can be picked.
            if (side.Active.Moves.Any(m => m.IsEmpty && m.PP != 0))
            {
                Report(player, FatalGlitch.StruggleFreeze);
            }

            side.LastSelectedMove = StruggleId();
            return;
        }

        side.LastSelectedMove = side.Active.Moves[choice.Data - 1].Id;
        side.LastMove.Index = choice.Data;
    }

    private byte StruggleId()
    {
        byte id = Data.MoveId(MoveTag.Struggle);
        return id != 0 ? id : throw new InvalidOperationException("Struggle is needed but the game data has no move tagged Struggle.");
    }

    // core.asm SwitchPlayerMon / SwitchEnemyMon and the send-out code.
    private void SwitchIn(Player player, byte position, bool initial)
    {
        Side side = GetSide(player);
        Side foe = GetFoe(player);
        ActiveCreature active = side.Active;
        Creature incoming = side.Get(position);

        if (incoming.IsFainted || (position == 1 && !initial))
        {
            throw new InvalidOperationException($"Cannot switch {player} to party position {position}.");
        }

        (side.Order[0], side.Order[position - 1]) = (side.Order[position - 1], side.Order[0]);

        side.LastMove.Index = 1;
        side.LastUsedMove = 0;
        foe.LastUsedMove = 0;

        active.Stats = incoming.Stats;
        active.Species = incoming.Species;
        active.Type1 = incoming.Species.Type1;
        active.Type2 = incoming.Species.Type2;
        active.Boosts = default;
        active.Volatiles = default;
        incoming.Moves.CopyTo(active.Moves, 0);

        ApplyStatusPenalty(incoming.Status, ref active.Stats);

        foe.Active.Volatiles.Binding = false;

        _log.Write(new SwitchEvent(ActiveIdent(player), incoming.Species.Id, incoming.Level, incoming.Hp, incoming.Stats.Hp, incoming.Status));
    }

    // core.asm QuarterSpeedDueToParalysis / HalveAttackDueToBurn.
    private static void ApplyStatusPenalty(byte status, ref Stats stats)
    {
        if (Status.IsParalyzed(status))
        {
            stats.Speed = (ushort)Math.Max(stats.Speed / 4, 1);
        }
        else if (Status.IsBurned(status))
        {
            stats.Attack = (ushort)Math.Max(stats.Attack / 2, 1);
        }
    }

    // core.asm MainInBattleLoop: who goes first.
    private Player TurnOrder(Choice c1, Choice c2)
    {
        if (c1.Type == ChoiceType.Pass)
        {
            return Player.P2;
        }

        if (c2.Type == ChoiceType.Pass)
        {
            return Player.P1;
        }

        if ((c1.Type == ChoiceType.Switch) != (c2.Type == ChoiceType.Switch))
        {
            return c1.Type == ChoiceType.Switch ? Player.P1 : Player.P2;
        }

        // Switches happen at once on each player's own screen; no roll is made.
        if (c1.Type == ChoiceType.Switch && c2.Type == ChoiceType.Switch)
        {
            return Player.P1;
        }

        byte m1 = GetSide(Player.P1).LastSelectedMove;
        byte m2 = GetSide(Player.P2).LastSelectedMove;
        bool qa1 = IsTagged(m1, MoveTag.QuickAttack);
        bool qa2 = IsTagged(m2, MoveTag.QuickAttack);
        if (qa1 != qa2)
        {
            return qa1 ? Player.P1 : Player.P2;
        }

        bool counter1 = IsTagged(m1, MoveTag.Counter);
        bool counter2 = IsTagged(m2, MoveTag.Counter);
        if (counter1 != counter2)
        {
            return counter1 ? Player.P2 : Player.P1;
        }

        ushort spe1 = GetSide(Player.P1).Active.Stats.Speed;
        ushort spe2 = GetSide(Player.P2).Active.Stats.Speed;
        if (spe1 == spe2)
        {
            return Rolls.SpeedTie(this) ? Player.P1 : Player.P2;
        }

        return spe1 > spe2 ? Player.P1 : Player.P2;
    }

    private bool IsTagged(byte moveId, MoveTag tag)
    {
        byte id = Data.MoveId(tag);
        return id != 0 && moveId == id;
    }

    private BattleResult? DoTurn(Player player, Choice playerChoice, bool playerRewrap, bool playerSkip, Player foePlayer, Choice foeChoice, bool foeRewrap, bool foeSkip)
    {
        bool residual = true;
        bool replace = GetSide(player).Stored.IsFainted;
        ExecuteMove(player, playerChoice, playerRewrap, playerSkip, ref residual);
        if (!replace)
        {
            if (playerChoice.Type != ChoiceType.Switch && CheckFaint(foePlayer) is { } r1)
            {
                return r1;
            }

            if (residual)
            {
                HandleResidual(player);
            }

            if (CheckFaint(player) is { } r2)
            {
                return r2;
            }
        }
        else if (foeChoice.Type == ChoiceType.Pass)
        {
            return null;
        }

        residual = true;
        replace = GetSide(foePlayer).Stored.IsFainted;
        ExecuteMove(foePlayer, foeChoice, foeRewrap, foeSkip, ref residual);
        if (!replace)
        {
            if (foeChoice.Type != ChoiceType.Switch && CheckFaint(player) is { } r3)
            {
                return r3;
            }

            if (residual)
            {
                HandleResidual(foePlayer);
            }

            if (CheckFaint(foePlayer) is { } r4)
            {
                return r4;
            }
        }

        return null;
    }

    private void ExecuteMove(Player player, Choice choice, bool rewrap, bool skip, ref bool residual)
    {
        Side side = GetSide(player);

        if (choice.Type == ChoiceType.Switch)
        {
            SwitchIn(player, choice.Data, initial: false);
            return;
        }

        // The item was used before anyone moved.
        if (choice.Type == ChoiceType.Item)
        {
            return;
        }

        if (side.LastSelectedMove == Side.SkipTurnMove)
        {
            if (GetFoe(player).Active.Volatiles.Binding)
            {
                _log.Write(new CantEvent(ActiveIdent(player), CantReason.Bound));
            }

            return;
        }

        byte slot = choice.Data;
        bool auto = false;

        // GLITCH: Freeze top move selection desync and PP underflow. Move(0) means "no input": the
        // cartridge reuses the last selected move and the last menu slot.
        if (slot == 0 && side.LastSelectedMove != 0 && side.LastSelectedMove != Data.MoveId(MoveTag.Struggle))
        {
            slot = side.LastMove.Index;
            ActiveCreature active = side.Active;
            byte status = side.Stored.Status;
            bool busy = IsForced(active) || rewrap || active.Volatiles.Binding || active.Volatiles.Bide
                || Data.GetMove(side.LastSelectedMove).Effect == MoveEffect.HyperBeam
                || Status.IsFrozen(status) || Status.IsAsleep(status);

            // Otherwise the creature thawed (or woke) since the choice was made. The two Game Boys
            // agree only if the last selected move happens to be in the first slot.
            if (!busy && (slot != 1 || active.Moves[0].Id != side.LastSelectedMove))
            {
                Report(player, FatalGlitch.ThawDesync);
            }

            auto = true;
        }

        bool skipCan = false;
        bool skipPP = false;
        switch (BeforeMove(player, skip, ref residual))
        {
            case BeforeMoveResult.Done:
                return;
            case BeforeMoveResult.SkipCan:
                skipCan = true;
                break;
            case BeforeMoveResult.SkipPP:
                skipPP = true;
                break;
        }

        if (!skipCan && !CanMove(player, slot, auto, skipPP, from: 0, ref residual))
        {
            return;
        }

        DoMove(player, slot, auto, ref residual);
    }

    // core.asm CheckPlayerStatusConditions / CheckEnemyStatusConditions, in the cartridge's order.
    // Burn and poison do nothing here.
    private BeforeMoveResult BeforeMove(Player player, bool skip, ref bool residual)
    {
        Side side = GetSide(player);
        Side foe = GetFoe(player);
        ActiveCreature active = side.Active;
        Creature stored = side.Stored;
        ref Volatiles v = ref active.Volatiles;
        Ident ident = ActiveIdent(player);

        // Sleep counts down with no roll; waking up uses the turn.
        if (Status.IsAsleep(stored.Status))
        {
            byte before = stored.Status;
            stored.Status--;
            if (Status.SleepTurns(stored.Status) == 0)
            {
                _log.Write(new CureStatusEvent(ident, before, CureStatusReason.Message));
                stored.Status = Status.None;
            }
            else
            {
                _log.Write(new CantEvent(ident, CantReason.Sleep));
            }

            side.LastUsedMove = 0;
            return BeforeMoveResult.Done;
        }

        if (Status.IsFrozen(stored.Status))
        {
            _log.Write(new CantEvent(ident, CantReason.Freeze));
            side.LastUsedMove = 0;
            return BeforeMoveResult.Done;
        }

        if (skip || foe.Active.Volatiles.Binding)
        {
            _log.Write(new CantEvent(ident, CantReason.Bound));
            return BeforeMoveResult.Done;
        }

        if (v.Flinch)
        {
            v.Flinch = false;
            _log.Write(new CantEvent(ident, CantReason.Flinch));
            return BeforeMoveResult.Done;
        }

        if (v.Recharging)
        {
            v.Recharging = false;
            _log.Write(new CantEvent(ident, CantReason.Recharge));
            return BeforeMoveResult.Done;
        }

        if (v.DisableTurns > 0)
        {
            v.DisableTurns--;
            if (v.DisableTurns == 0)
            {
                v.DisabledSlot = 0;
                v.DisabledMove = 0;
                _log.Write(new EndEvent(ident, EndReason.Disable));
            }
        }

        // The creature thawed since the choice was made, and there is no last selected move to use.
        if (side.LastSelectedMove == 0)
        {
            Report(player, FatalGlitch.ThawWithoutMove);
            return BeforeMoveResult.Done;
        }

        if (v.Confusion)
        {
            Check(v.ConfusionTurns > 0, "confused with 0 turns left");
            v.ConfusionTurns--;
            if (v.ConfusionTurns == 0)
            {
                v.Confusion = false;
                _log.Write(new EndEvent(ident, EndReason.Confusion));
            }
            else
            {
                _log.Write(new ActivateEvent(ident, ActivateReason.Confusion));
                if (Rolls.Confused(this))
                {
                    if (!v.Rage)
                    {
                        v.State = 0;
                    }

                    v.Bide = false;
                    v.Thrashing = false;
                    v.MultiHit = false;
                    v.Flinch = false;
                    v.Charging = false;
                    v.Binding = false;
                    v.Invulnerable = false;

                    // The cartridge puts the user's Defense in the foe's Defense slot for the
                    // calculation and restores it after, so the *foe's* Reflect still applies.
                    ref Stats foeStats = ref foe.Active.Stats;
                    ushort foeDefense = foeStats.Defense;
                    foeStats.Defense = active.Stats.Defense;
                    CalcDamage(player, player.Foe(), ConfusionHit, crit: false);
                    foeStats.Defense = foeDefense;

                    // No type adjustment, damage roll or hit check. GLITCH: Substitute + Confusion
                    // glitch. The Substitute checked is the user's, the one damaged the foe's.
                    ApplyDamage(player, player.Foe(), DamageReason.Confusion);
                    return BeforeMoveResult.Done;
                }
            }
        }

        // core.asm .TriedToUseDisabledMoveCheck: compares the disabled move's id, not the slot.
        if (v.DisabledMove != 0 && v.DisabledMove == side.LastSelectedMove)
        {
            v.Charging = false;
            _log.Write(new CantEvent(ident, CantReason.Disable, side.LastSelectedMove));
            return BeforeMoveResult.Done;
        }

        if (Status.IsParalyzed(stored.Status) && Rolls.Paralyzed(this))
        {
            if (!v.Rage)
            {
                v.State = 0;
            }

            v.Bide = false;
            v.Thrashing = false;
            v.Charging = false;
            v.Binding = false;

            // GLITCH: Invulnerable is not cleared, so a creature fully paralysed during Fly or Dig
            // stays invulnerable.
            _log.Write(new CantEvent(ident, CantReason.Paralysis));
            return BeforeMoveResult.Done;
        }

        // core.asm .BideCheck: store damage; release double the total when the counter runs out.
        if (v.Bide)
        {
            Check(!v.Thrashing && !v.Rage, "Bide while thrashing or raging");
            v.State = (ushort)(v.State + LastDamage);
            v.Attacks--;
            if (v.Attacks != 0)
            {
                _log.Write(new ActivateEvent(ident, ActivateReason.Bide));
                return BeforeMoveResult.Done;
            }

            v.Bide = false;
            _log.Write(new EndEvent(ident, EndReason.Bide));

            LastDamage = (ushort)(v.State * 2);
            v.State = 0;
            if (LastDamage == 0)
            {
                _log.Write(new FailEvent(ident, FailReason.None));
                return BeforeMoveResult.Done;
            }

            ApplyDamage(player.Foe(), player.Foe(), DamageReason.None);
            if (!foe.Stored.IsFainted)
            {
                BuildRage(player.Foe());
            }

            return BeforeMoveResult.Done;
        }

        // core.asm .ThrashingAboutCheck: the move is used again with no PP cost; confusion follows
        // when it ends.
        if (v.Thrashing)
        {
            _log.Write(new MoveEvent(ident, side.LastSelectedMove, ActiveIdent(player.Foe())));
            v.Attacks--;
            if (v.Attacks == 0)
            {
                v.Thrashing = false;
                v.Confusion = true;
                v.ConfusionTurns = Rolls.ConfusionDuration(this);
                _log.Write(new StartEvent(ident, StartReason.ConfusionSilent));
            }

            return BeforeMoveResult.SkipCan;
        }

        // core.asm .MultiturnMoveCheck: a trapping move hits again for the same damage, with no
        // damage roll or hit check.
        if (v.Binding)
        {
            v.Attacks--;
            _log.Write(new MoveEvent(ident, side.LastSelectedMove, ActiveIdent(player.Foe())));
            if (LastDamage != 0)
            {
                ApplyDamage(player.Foe(), player.Foe(), DamageReason.None);
                if (!foe.Stored.IsFainted)
                {
                    BuildRage(player.Foe());
                }
            }

            return BeforeMoveResult.Done;
        }

        return v.Rage ? BeforeMoveResult.SkipPP : BeforeMoveResult.Ok;
    }

    // core.asm from CheckIfPlayerNeedsToChargeUp to the move's announcement. `from` is the id of the
    // Metronome / Mirror Move that called this move, or 0.
    private bool CanMove(Player player, byte slot, bool auto, bool skipPP, byte from, ref bool residual)
    {
        Side side = GetSide(player);
        MoveData move = Data.GetMove(side.LastSelectedMove);
        ref Volatiles v = ref side.Active.Volatiles;

        if (v.Charging)
        {
            v.Charging = false;
            v.Invulnerable = false;
        }
        else if (move.Effect.IsCharge())
        {
            _log.Write(new MoveEvent(ActiveIdent(player), side.LastSelectedMove, default, from));
            SetCounterable(side, move);
            ChargeEffect(player);
            return false;
        }

        side.LastUsedMove = side.LastSelectedMove;
        if (!skipPP)
        {
            DecrementPP(side, slot, auto);
        }

        Player target = move.Target == MoveTarget.Self ? player : player.Foe();
        _log.Write(new MoveEvent(ActiveIdent(player), side.LastSelectedMove, ActiveIdent(target), from));
        SetCounterable(side, move);

        if (move.Effect.RunsOnBegin())
        {
            OnBegin(player, move, slot, ref residual);
            return false;
        }

        if (move.Effect == MoveEffect.Thrashing)
        {
            ThrashingEffect(player);
        }
        else if (move.Effect == MoveEffect.Binding)
        {
            BindingEffect(player);
        }

        return true;
    }

    // The cartridge decides whether Counter works from the move data it last loaded; this flag
    // stands in for that state (see pkmn's setCounterable).
    private void SetCounterable(Side side, MoveData move)
    {
        side.LastMove.Counterable = !IsTagged(side.LastSelectedMove, MoveTag.Counter) && move.Power > 0
            && move.Type is CreatureType.Normal or CreatureType.Fighting;
    }

    // decrement_pp.asm DecrementPP. PP is 6 bits on the cartridge, so it wraps at 0.
    private void DecrementPP(Side side, byte slot, bool auto)
    {
        if (side.LastSelectedMove == Data.MoveId(MoveTag.Struggle))
        {
            return;
        }

        ref Volatiles v = ref side.Active.Volatiles;
        if (v.Bide)
        {
            return;
        }

        ref MoveSlot active = ref side.Active.Moves[slot - 1];
        Check(active.PP > 0 || auto, "PP underflow");
        active.PP = (byte)((active.PP - 1) & 63);
        if (v.Transform)
        {
            return;
        }

        ref MoveSlot stored = ref side.Stored.Moves[slot - 1];
        stored.PP = (byte)((stored.PP - 1) & 63);
    }

    // core.asm MetronomePickMove / MirrorMoveCopyMove give back the PP that the calling move's
    // deduction will take again. GLITCH: there is no Transform check, so the stored slot is raised
    // even when the creature is transformed (and its stored slot may be empty or another move).
    private static void IncrementPP(Side side, byte slot)
    {
        ref MoveSlot active = ref side.Active.Moves[slot - 1];
        active.PP = (byte)((active.PP + 1) & 63);
        ref MoveSlot stored = ref side.Stored.Moves[slot - 1];
        stored.PP = (byte)((stored.PP + 1) & 63);
    }

    // Effects that run instead of the damage steps (cartridge "ResidualEffects1").
    private void OnBegin(Player player, MoveData move, byte slot, ref bool residual)
    {
        switch (move.Effect)
        {
            case MoveEffect.Confusion:
                ConfusionEffect(player, move);
                break;
            case MoveEffect.Conversion:
                ConversionEffect(player);
                break;
            case MoveEffect.FocusEnergy:
                FocusEnergyEffect(player);
                break;
            case MoveEffect.Haze:
                HazeEffect(player);
                break;
            case MoveEffect.Heal:
                HealEffect(player);
                break;
            case MoveEffect.LeechSeed:
                LeechSeedEffect(player, move);
                break;
            case MoveEffect.LightScreen:
                LightScreenEffect(player);
                break;
            case MoveEffect.Mimic:
                MimicEffect(player, move, slot);
                break;
            case MoveEffect.Mist:
                MistEffect(player);
                break;
            case MoveEffect.Paralyze:
                ParalyzeEffect(player, move);
                break;
            case MoveEffect.Poison:
                PoisonEffect(player, move);
                break;
            case MoveEffect.Reflect:
                ReflectEffect(player);
                break;
            case MoveEffect.Splash:
                SplashEffect(player);
                break;
            case MoveEffect.Substitute:
                SubstituteEffect(player);
                break;
            case MoveEffect.SwitchAndTeleport:
                SwitchAndTeleportEffect(player);
                break;
            case MoveEffect.Transform:
                TransformEffect(player);
                break;
            default:
                throw new InvalidOperationException($"Effect {move.Effect} does not run on its own.");
        }
    }

    // core.asm HandlePlayerMonFainted / HandleEnemyMonFainted (and the double-faint path of
    // HandleEnemyMonFainted). Checks whether `player`'s creature fainted; if so, the foe's may have
    // fainted too (e.g. Explosion). Returns the result that ends the update, or null.
    private BattleResult? CheckFaint(Player player)
    {
        Side side = GetSide(player);
        if (!side.Stored.IsFainted)
        {
            return null;
        }

        Side foe = GetFoe(player);
        bool foeFainted = foe.Stored.IsFainted;
        bool playerOut = side.FindFirstAlive() == 0;
        bool foeOut = foeFainted && foe.FindFirstAlive() == 0;
        bool more = playerOut || foeOut;

        Faint(player, done: !(more || foeFainted));
        if (foeFainted)
        {
            Faint(player.Foe(), done: !more);
        }

        if (playerOut && foeOut)
        {
            _log.Write(new TieEvent());
            return BattleResult.Tie;
        }

        if (playerOut)
        {
            _log.Write(new WinEvent(player.Foe()));
            return player == Player.P1 ? BattleResult.Lose : BattleResult.Win;
        }

        if (foeOut)
        {
            _log.Write(new WinEvent(player));
            return player == Player.P1 ? BattleResult.Win : BattleResult.Lose;
        }

        ChoiceType foeChoice = foeFainted ? ChoiceType.Switch : ChoiceType.Pass;
        return player == Player.P1
            ? new BattleResult(ResultType.None, ChoiceType.Switch, foeChoice)
            : new BattleResult(ResultType.None, foeChoice, ChoiceType.Switch);
    }

    private void Faint(Player player, bool done)
    {
        Side side = GetSide(player);
        Side foe = GetFoe(player);
        Check(side.Stored.IsFainted, "fainting with HP left");

        // GLITCH: if the foe is storing energy with Bide, the faint clears only the high byte of its
        // stored damage on its own Game Boy, and all of it on the other one.
        ref Volatiles foeVolatiles = ref foe.Active.Volatiles;
        if (foeVolatiles.Bide)
        {
            foeVolatiles.State &= 255;
            if (foeVolatiles.State != 0)
            {
                Report(player.Foe(), FatalGlitch.BideDesync);
            }
        }

        // The switch-in clears these anyway; clearing them now keeps the state shown at the
        // decision point consistent (as pkmn does).
        side.Active.Volatiles = default;
        side.LastUsedMove = 0;
        foe.LastUsedMove = 0;
        side.Stored.Status = Status.None;

        _log.Write(new FaintEvent(ActiveIdent(player), done));
    }

    // core.asm HandlePoisonBurnLeechSeed. No rolls. Runs even if the user is already at 0 HP
    // (e.g. from recoil), logging 0 damage ("Poison/Burn animation with 0 HP").
    private void HandleResidual(Player player)
    {
        Side side = GetSide(player);
        Creature stored = side.Stored;
        Ident ident = ActiveIdent(player);
        ref Volatiles v = ref side.Active.Volatiles;

        bool burned = Status.IsBurned(stored.Status);
        if (burned || Status.IsPoisoned(stored.Status))
        {
            int damage = Math.Max(stored.Stats.Hp / 16, 1);
            if (v.Toxic)
            {
                v.ToxicCounter++;
                damage *= v.ToxicCounter;
            }

            stored.Hp -= (ushort)Math.Min(damage, stored.Hp);
            _log.Write(new DamageEvent(ident, stored.Hp, stored.Stats.Hp, stored.Status, burned ? DamageReason.Burn : DamageReason.Poison));
        }

        if (v.LeechSeed)
        {
            Creature foe = GetFoe(player).Stored;
            int damage = Math.Max(stored.Stats.Hp / 16, 1);

            // GLITCH: Leech Seed shares (and raises) the Toxic counter.
            if (v.Toxic)
            {
                v.ToxicCounter++;
                damage *= v.ToxicCounter;
            }

            int amount = Math.Min(damage, stored.Hp);
            stored.Hp -= (ushort)amount;
            if (amount > 0)
            {
                _log.Write(new DamageEvent(ident, stored.Hp, stored.Stats.Hp, stored.Status, DamageReason.LeechSeed));
            }

            // The foe gets the uncapped amount back.
            ushort before = foe.Hp;
            foe.Hp = (ushort)Math.Min(foe.Hp + damage, foe.Stats.Hp);
            if (foe.Hp > before)
            {
                _log.Write(new HealEvent(ActiveIdent(player.Foe()), foe.Hp, foe.Stats.Hp, foe.Status, HealReason.Silent));
            }
        }
    }

    private BattleResult EndTurn()
    {
        Turn++;
        if (Turn == ushort.MaxValue)
        {
            _log.Write(new TieEvent());
            return BattleResult.Tie;
        }

        _log.Write(new TurnEvent(Turn));
        return BattleResult.Default;
    }

    internal void Log(BattleEvent e) => _log.Write(e);

    /// <summary>The original games would break here. The battle goes on.</summary>
    private void Report(Player player, FatalGlitch glitch) => _log.Write(new FatalGlitchEvent(ActiveIdent(player), glitch));

    private static void Check(bool condition, string what)
    {
        if (!condition)
        {
            throw new InvalidOperationException($"Engine invariant broken: {what}.");
        }
    }
}
