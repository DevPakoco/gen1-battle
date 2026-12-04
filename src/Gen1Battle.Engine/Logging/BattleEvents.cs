using Gen1Battle.State;

namespace Gen1Battle.Logging;

// Structured battle events. Their kinds and reasons follow pkmn/engine's protocol (itself based on
// Pokémon Showdown's), restricted to what Generation I uses, so ported tests keep their meaning.
// Records compare by value, so tests can compare whole event lists.

public abstract record BattleEvent;

/// <summary>A creature used a move. <paramref name="FromMove"/> is set when it was called by another move (e.g. Metronome).</summary>
public sealed record MoveEvent(Ident Source, byte Move, Ident Target, byte FromMove = 0) : BattleEvent;

public sealed record SwitchEvent(Ident Who, byte Species, byte Level, ushort Hp, ushort MaxHp, byte Status) : BattleEvent;

/// <summary>A player used an item on a creature. What it did follows.</summary>
public sealed record ItemEvent(Player Player, byte Item, Ident Target) : BattleEvent;

public sealed record CantEvent(Ident Who, CantReason Reason, byte Move = 0) : BattleEvent;

/// <summary>A creature fainted. <paramref name="Done"/> is true when no more events follow in this update.</summary>
public sealed record FaintEvent(Ident Who, bool Done) : BattleEvent;

public sealed record TurnEvent(ushort Number) : BattleEvent;

public sealed record WinEvent(Player Winner) : BattleEvent;

public sealed record TieEvent : BattleEvent;

public sealed record DamageEvent(Ident Who, ushort Hp, ushort MaxHp, byte Status, DamageReason Reason, Ident Of = default) : BattleEvent;

public sealed record HealEvent(Ident Who, ushort Hp, ushort MaxHp, byte Status, HealReason Reason, Ident Of = default) : BattleEvent;

public sealed record StatusEvent(Ident Who, byte Status, StatusReason Reason, byte FromMove = 0) : BattleEvent;

public sealed record CureStatusEvent(Ident Who, byte Status, CureStatusReason Reason) : BattleEvent;

public sealed record BoostEvent(Ident Who, BoostReason Stat, sbyte Amount) : BattleEvent;

public sealed record ClearAllBoostEvent : BattleEvent;

public sealed record FailEvent(Ident Who, FailReason Reason) : BattleEvent;

public sealed record MissEvent(Ident Source) : BattleEvent;

public sealed record HitCountEvent(Ident Who, byte Count) : BattleEvent;

public sealed record PrepareEvent(Ident Source, byte Move) : BattleEvent;

public sealed record MustRechargeEvent(Ident Who) : BattleEvent;

public sealed record ActivateEvent(Ident Who, ActivateReason Reason) : BattleEvent;

/// <summary>
/// A volatile condition started. <paramref name="Arg1"/>/<paramref name="Arg2"/>: the new types for
/// TypeChange (as <see cref="Data.CreatureType"/> values), the move for Disable/Mimic.
/// <paramref name="Of"/>: the creature whose types were copied (TypeChange).
/// </summary>
public sealed record StartEvent(Ident Who, StartReason Reason, byte Arg1 = 0, byte Arg2 = 0, Ident Of = default) : BattleEvent;

/// <summary>A field-wide effect happened (Pay Day's coins).</summary>
public sealed record FieldActivateEvent : BattleEvent;

public sealed record EndEvent(Ident Who, EndReason Reason) : BattleEvent;

public sealed record OhkoEvent : BattleEvent;

public sealed record CritEvent(Ident Who) : BattleEvent;

public sealed record SuperEffectiveEvent(Ident Who) : BattleEvent;

public sealed record ResistedEvent(Ident Who) : BattleEvent;

public sealed record ImmuneEvent(Ident Who, ImmuneReason Reason = ImmuneReason.None) : BattleEvent;

public sealed record TransformEvent(Ident Source, Ident Target) : BattleEvent;

/// <summary>The previous move had no visible animation.</summary>
public sealed record LastStillEvent : BattleEvent;

/// <summary>The previous move missed.</summary>
public sealed record LastMissEvent : BattleEvent;

/// <summary>
/// The original games would have frozen or desynced here. The battle goes on, and <paramref name="Who"/> is the
/// creature that caused it.
/// </summary>
public sealed record FatalGlitchEvent(Ident Who, FatalGlitch Glitch) : BattleEvent;

public enum CantReason : byte { Sleep, Freeze, Paralysis, Bound, Flinch, Disable, Recharge, PP }

public enum DamageReason : byte { None, Poison, Burn, Confusion, LeechSeed, RecoilOf }

public enum HealReason : byte { None, Silent, Drain }

public enum StatusReason : byte { None, Silent, From }

public enum CureStatusReason : byte { Message, Silent }

public enum BoostReason : byte { Rage, Attack, Defense, Speed, Special, Accuracy, Evasion }

public enum FailReason : byte { None, Sleep, Poison, Burn, Freeze, Paralysis, Toxic, Substitute, Weak }

public enum ActivateReason : byte { Bide, Confusion, Haze, Mist, Struggle, Substitute, Splash }

public enum StartReason : byte
{
    Bide,
    Confusion,
    ConfusionSilent,
    FocusEnergy,
    LeechSeed,
    LightScreen,
    Mist,
    Reflect,
    Substitute,
    TypeChange,
    Disable,
    Mimic,
    XAccuracy,
}

public enum EndReason : byte
{
    Disable,
    Confusion,
    Bide,
    Substitute,
    DisableSilent,
    ConfusionSilent,
    MistSilent,
    FocusEnergySilent,
    LeechSeedSilent,
    ToxicSilent,
    LightScreenSilent,
    ReflectSilent,
    BideSilent,
    XAccuracySilent,
}

public enum ImmuneReason : byte { None, OHKO }
