namespace Gen1Battle.Data;

/// <summary>
/// Marks the moves the cartridge recognises by their id rather than by their effect. Each tag may
/// be used by at most one move in a data set.
/// </summary>
public enum MoveTag : byte
{
    None,
    /// <summary>Goes first (checked by id in the turn order).</summary>
    QuickAttack,
    /// <summary>Goes last; returns double the last damage.</summary>
    Counter,
    /// <summary>Used when no other move can be selected.</summary>
    Struggle,
    /// <summary>Set damage of 20.</summary>
    SonicBoom,
    /// <summary>Set damage of 40.</summary>
    DragonRage,
    /// <summary>Set damage equal to the user's level.</summary>
    SeismicToss,
    /// <summary>Set damage equal to the user's level.</summary>
    NightShade,
    /// <summary>Random damage up to 1.5 × the user's level.</summary>
    Psywave,
    /// <summary>A <see cref="MoveEffect.Poison"/> move that poisons badly (damage grows each turn).</summary>
    Toxic,
    /// <summary>A <see cref="MoveEffect.Heal"/> move that heals fully and puts the user to sleep.</summary>
    Rest,
    /// <summary>A <see cref="MoveEffect.Charge"/> move that makes the user invulnerable while it charges (Fly uses <see cref="MoveEffect.Fly"/>).</summary>
    Dig,
}
