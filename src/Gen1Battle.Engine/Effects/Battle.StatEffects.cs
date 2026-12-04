// Stat stage moves and secondary stat drops. Ported from pkmn/engine src/lib/gen1/mechanics.zig
// (`Effects.boost`, `Effects.unboost`, `unmodifiedStats`, `statusModify`; MIT, Copyright (c)
// 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md), cartridge mode only, and checked
// against pokeyellow engine/battle/effects.asm (StatModifierUpEffect, StatModifierDownEffect).
using Gen1Battle.Data;
using Gen1Battle.Logging;
using Gen1Battle.Rules;
using Gen1Battle.State;

namespace Gen1Battle;

public sealed partial class Battle
{
    /// <summary>Highest value a modified stat can reach (cartridge MAX_STAT_VALUE).</summary>
    private const ushort MaxStatValue = 999;

    private enum StageStat
    {
        Attack,
        Defense,
        Speed,
        Special,
        Accuracy,
        Evasion,
    }

    // Rage raises Attack through here too.
    private void Boost(Player player, MoveEffect effect)
    {
        (StageStat stat, int n, BoostReason reason) = effect switch
        {
            MoveEffect.AttackUp1 => (StageStat.Attack, 1, BoostReason.Attack),
            MoveEffect.AttackUp2 => (StageStat.Attack, 2, BoostReason.Attack),
            MoveEffect.Rage => (StageStat.Attack, 1, BoostReason.Rage),
            MoveEffect.DefenseUp1 => (StageStat.Defense, 1, BoostReason.Defense),
            MoveEffect.DefenseUp2 => (StageStat.Defense, 2, BoostReason.Defense),
            MoveEffect.SpeedUp2 => (StageStat.Speed, 2, BoostReason.Speed),
            MoveEffect.SpecialUp1 => (StageStat.Special, 1, BoostReason.Special),
            MoveEffect.SpecialUp2 => (StageStat.Special, 2, BoostReason.Special),
            MoveEffect.EvasionUp1 => (StageStat.Evasion, 1, BoostReason.Evasion),
            _ => throw new ArgumentOutOfRangeException(nameof(effect), effect, "Not a stat-raising effect."),
        };

        Boost(player, stat, n, reason);
    }

    // effects.asm StatModifierUpEffect. X items call it directly.
    private void Boost(Player player, StageStat stat, int n, BoostReason reason)
    {
        Side side = GetSide(player);
        ActiveCreature active = side.Active;
        Ident ident = ActiveIdent(player);

        int stage = GetStage(active.Boosts, stat);
        if (stage == 6)
        {
            _log.Write(new FailEvent(ident, FailReason.None));
            return;
        }

        stage = Math.Min(6, stage + n);
        if (stat == StageStat.Evasion)
        {
            SetStage(ref active.Boosts, stat, stage);
        }
        else
        {
            // GLITCH: a stat already at 999 fails, but the stage still goes up by 1 (the cartridge
            // undoes only one of the stages it added).
            if (GetStat(active.Stats, stat) == MaxStatValue)
            {
                SetStage(ref active.Boosts, stat, stage - 1);
                _log.Write(new FailEvent(ident, FailReason.None));
                return;
            }

            SetStage(ref active.Boosts, stat, stage);
            int value = StatStages.Apply(GetStat(UnmodifiedStats(side), stat), stage);
            SetStat(ref active.Stats, stat, Math.Min(MaxStatValue, value));
        }

        _log.Write(new BoostEvent(ident, reason, (sbyte)n));

        // GLITCH: Stat modification errors. The *foe's* burn or paralysis penalty is applied again.
        Side foe = GetFoe(player);
        ApplyStatusPenalty(foe.Stored.Status, ref foe.Active.Stats);
    }

    // effects.asm StatModifierDownEffect: stat-lowering moves (with an accuracy roll) and
    // secondary stat drops (with their own roll; no extra 25% miss roll in link battles).
    private void Unboost(Player player, MoveData move)
    {
        (StageStat stat, int n) = move.Effect switch
        {
            MoveEffect.AttackDown1 or MoveEffect.AttackDownChance => (StageStat.Attack, 1),
            MoveEffect.DefenseDown1 or MoveEffect.DefenseDownChance => (StageStat.Defense, 1),
            MoveEffect.DefenseDown2 => (StageStat.Defense, 2),
            MoveEffect.SpeedDown1 or MoveEffect.SpeedDownChance => (StageStat.Speed, 1),
            MoveEffect.SpecialDownChance => (StageStat.Special, 1),
            MoveEffect.AccuracyDown1 => (StageStat.Accuracy, 1),
            _ => throw new ArgumentOutOfRangeException(nameof(move), move.Effect, "Not a stat-lowering effect."),
        };

        Side foe = GetFoe(player);
        ActiveCreature target = foe.Active;
        Ident foeIdent = ActiveIdent(player.Foe());
        bool secondary = move.Effect is MoveEffect.AttackDownChance or MoveEffect.DefenseDownChance
            or MoveEffect.SpeedDownChance or MoveEffect.SpecialDownChance;

        if (target.Volatiles.Substitute)
        {
            if (!secondary)
            {
                _log.Write(new FailEvent(foeIdent, FailReason.None));
            }

            return;
        }

        if (secondary)
        {
            if (!Rolls.Unboost(this) || target.Volatiles.Invulnerable)
            {
                return;
            }
        }
        else if (!CheckHit(player, move))
        {
            // CheckHit covers Fly/Dig and Mist.
            return;
        }

        int stage = GetStage(target.Boosts, stat);
        if (stage == -6)
        {
            if (!secondary)
            {
                _log.Write(new FailEvent(foeIdent, FailReason.None));
            }

            return;
        }

        stage = Math.Max(-6, stage - n);
        if (stat == StageStat.Accuracy)
        {
            SetStage(ref target.Boosts, stat, stage);
        }
        else
        {
            // GLITCH: a stat already at 1 fails, but a 2-stage drop still lowers the stage by 1.
            if (GetStat(target.Stats, stat) == 1)
            {
                SetStage(ref target.Boosts, stat, stage + 1);
                _log.Write(new FailEvent(foeIdent, FailReason.None));
                return;
            }

            SetStage(ref target.Boosts, stat, stage);
            int value = StatStages.Apply(GetStat(UnmodifiedStats(foe), stat), stage);
            SetStat(ref target.Stats, stat, Math.Max(1, value));
        }

        _log.Write(new BoostEvent(foeIdent, ToReason(stat), (sbyte)-n));

        // GLITCH: Stat modification errors. The target's own burn or paralysis penalty is applied again.
        ApplyStatusPenalty(foe.Stored.Status, ref target.Stats);
    }

    // The stats stages are applied to: the creature's own, or those of the one it transformed into.
    private Stats UnmodifiedStats(Side side)
    {
        if (!side.Active.Volatiles.Transform)
        {
            return side.Stored.Stats;
        }

        Ident target = side.Active.Volatiles.TransformTarget;
        return GetSide(target.Player).Party[target.Index - 1].Stats;
    }

    private static BoostReason ToReason(StageStat stat) => stat switch
    {
        StageStat.Attack => BoostReason.Attack,
        StageStat.Defense => BoostReason.Defense,
        StageStat.Speed => BoostReason.Speed,
        StageStat.Special => BoostReason.Special,
        StageStat.Accuracy => BoostReason.Accuracy,
        _ => BoostReason.Evasion,
    };

    private static int GetStage(Boosts b, StageStat stat) => stat switch
    {
        StageStat.Attack => b.Attack,
        StageStat.Defense => b.Defense,
        StageStat.Speed => b.Speed,
        StageStat.Special => b.Special,
        StageStat.Accuracy => b.Accuracy,
        _ => b.Evasion,
    };

    private static void SetStage(ref Boosts b, StageStat stat, int value)
    {
        sbyte v = (sbyte)value;
        switch (stat)
        {
            case StageStat.Attack: b.Attack = v; break;
            case StageStat.Defense: b.Defense = v; break;
            case StageStat.Speed: b.Speed = v; break;
            case StageStat.Special: b.Special = v; break;
            case StageStat.Accuracy: b.Accuracy = v; break;
            default: b.Evasion = v; break;
        }
    }

    private static ushort GetStat(Stats s, StageStat stat) => stat switch
    {
        StageStat.Attack => s.Attack,
        StageStat.Defense => s.Defense,
        StageStat.Speed => s.Speed,
        StageStat.Special => s.Special,
        _ => throw new ArgumentOutOfRangeException(nameof(stat), stat, "Accuracy and evasion have no stat."),
    };

    private static void SetStat(ref Stats s, StageStat stat, int value)
    {
        ushort v = (ushort)value;
        switch (stat)
        {
            case StageStat.Attack: s.Attack = v; break;
            case StageStat.Defense: s.Defense = v; break;
            case StageStat.Speed: s.Speed = v; break;
            case StageStat.Special: s.Special = v; break;
            default: throw new ArgumentOutOfRangeException(nameof(stat), stat, "Accuracy and evasion have no stat.");
        }
    }
}
