namespace Gen1Battle.Data;

/// <summary>
/// What a move does besides (or instead of) plain damage. Each value maps to one cartridge effect
/// routine; see docs/mechanics.md. The groups match the order in which the
/// cartridge runs them.
/// </summary>
public enum MoveEffect : byte
{
    /// <summary>Plain damage.</summary>
    None,

    // Runs on its own instead of the damage steps (cartridge "ResidualEffects1").
    Confusion,
    Conversion,
    FocusEnergy,
    Haze,
    Heal,
    LeechSeed,
    LightScreen,
    Mimic,
    Mist,
    Paralyze,
    Poison,
    Reflect,
    Splash,
    Substitute,
    SwitchAndTeleport,
    Transform,

    // Runs after the hit check (cartridge "ResidualEffects2").
    AccuracyDown1,
    AttackDown1,
    DefenseDown1,
    DefenseDown2,
    SpeedDown1,
    AttackUp1,
    AttackUp2,
    Bide,
    DefenseUp1,
    DefenseUp2,
    EvasionUp1,
    Sleep,
    SpecialUp1,
    SpecialUp2,
    SpeedUp2,

    // Always happen when the move hits (cartridge "AlwaysHappenSideEffects").
    DrainHP,
    DreamEater,
    Explode,
    JumpKick,
    PayDay,
    Rage,
    Recoil,

    // Handled specially before or during the damage steps (cartridge "SpecialEffects").
    Binding,
    Charge,

    /// <summary>A two-turn move that makes the user invulnerable while it charges (cartridge FLY_EFFECT).</summary>
    Fly,
    SpecialDamage,
    SuperFang,
    Swift,
    Thrashing,

    // Hit more than once.
    DoubleHit,
    MultiHit,
    Twineedle,

    // Secondary effects that need the target to survive.
    AttackDownChance,
    DefenseDownChance,
    SpeedDownChance,
    SpecialDownChance,
    BurnChance1,
    BurnChance2,
    ConfusionChance,
    FlinchChance1,
    FlinchChance2,
    FreezeChance,
    ParalyzeChance1,
    ParalyzeChance2,
    PoisonChance1,
    PoisonChance2,

    // Other.
    Disable,
    HighCritical,
    HyperBeam,
    Metronome,
    MirrorMove,
    OHKO,
}

public static class MoveEffectExtensions
{
    /// <summary>Runs by itself at the start of the move, with no damage step.</summary>
    public static bool RunsOnBegin(this MoveEffect effect) =>
        effect is >= MoveEffect.Confusion and <= MoveEffect.Transform;

    /// <summary>Lowers a stat of the target as the move's main effect.</summary>
    public static bool IsStatDown(this MoveEffect effect) =>
        effect is >= MoveEffect.AccuracyDown1 and <= MoveEffect.SpeedDown1;

    /// <summary>Runs after the hit check, with no damage step.</summary>
    public static bool RunsOnEnd(this MoveEffect effect) =>
        effect is >= MoveEffect.AccuracyDown1 and <= MoveEffect.SpeedUp2;

    /// <summary>Happens whenever the move hits, even if the target faints.</summary>
    public static bool AlwaysHappens(this MoveEffect effect) =>
        effect is >= MoveEffect.DrainHP and <= MoveEffect.Recoil;

    /// <summary>
    /// Handled by the engine itself rather than by the secondary-effect step: "always happen"
    /// effects, the special damage group and DoubleHit/MultiHit (not Twineedle, whose poison chance
    /// runs as a secondary effect).
    /// </summary>
    public static bool IsSpecial(this MoveEffect effect) =>
        effect is >= MoveEffect.DrainHP and <= MoveEffect.MultiHit;

    /// <summary>A two-turn move: <see cref="MoveEffect.Charge"/> or <see cref="MoveEffect.Fly"/>.</summary>
    public static bool IsCharge(this MoveEffect effect) =>
        effect is MoveEffect.Charge or MoveEffect.Fly;

    /// <summary>Hits more than once.</summary>
    public static bool IsMultiHit(this MoveEffect effect) =>
        effect is >= MoveEffect.DoubleHit and <= MoveEffect.Twineedle;
}
