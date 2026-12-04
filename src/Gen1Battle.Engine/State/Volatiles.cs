namespace Gen1Battle.State;

/// <summary>
/// Conditions that last only while a creature stays in battle. Cleared on switch-out and faint.
/// Field meanings follow pkmn/engine's Gen 1 <c>Volatiles</c>.
/// </summary>
public record struct Volatiles
{
    public bool Bide { get; set; }

    /// <summary>Locked into Thrash / Petal Dance.</summary>
    public bool Thrashing { get; set; }

    /// <summary>In the middle of a multi-hit move.</summary>
    public bool MultiHit { get; set; }

    public bool Flinch { get; set; }

    /// <summary>First turn of a two-turn move done.</summary>
    public bool Charging { get; set; }

    /// <summary>Using a trapping move (Wrap etc.) on the foe.</summary>
    public bool Binding { get; set; }

    /// <summary>Semi-invulnerable (Fly / Dig).</summary>
    public bool Invulnerable { get; set; }

    public bool Confusion { get; set; }

    public bool Mist { get; set; }

    public bool FocusEnergy { get; set; }

    /// <summary>Used an X Accuracy: moves skip the accuracy roll.</summary>
    public bool XAccuracy { get; set; }

    public bool Substitute { get; set; }

    public bool Recharging { get; set; }

    public bool Rage { get; set; }

    public bool LeechSeed { get; set; }

    public bool Toxic { get; set; }

    public bool LightScreen { get; set; }

    public bool Reflect { get; set; }

    public bool Transform { get; set; }

    /// <summary>Turns of confusion left.</summary>
    public byte ConfusionTurns { get; set; }

    /// <summary>Attacks left for Thrash, Bide, trapping or multi-hit moves.</summary>
    public byte Attacks { get; set; }

    /// <summary>Bide's stored damage, or the accuracy that Thrash / Rage reuse.</summary>
    public ushort State { get; set; }

    /// <summary>HP left on the Substitute.</summary>
    public byte SubstituteHp { get; set; }

    /// <summary>Party ident (player and 1-based party index) of the creature this one transformed into.</summary>
    public Ident TransformTarget { get; set; }

    public byte DisableTurns { get; set; }

    /// <summary>The disabled move slot (1–4), or 0. Move selection skips this slot.</summary>
    public byte DisabledSlot { get; set; }

    /// <summary>
    /// Id of the move that was in <see cref="DisabledSlot"/> when it was disabled, or 0. The cartridge
    /// keeps it apart from the slot (wPlayerDisabledMoveNumber) and stops a move with this id from
    /// being used even if the slot now holds another move (e.g. after Transform).
    /// </summary>
    public byte DisabledMove { get; set; }

    /// <summary>Turns Toxic / Leech Seed damage has been growing.</summary>
    public byte ToxicCounter { get; set; }
}
