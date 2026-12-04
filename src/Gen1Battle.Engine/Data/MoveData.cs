namespace Gen1Battle.Data;

/// <summary>Who a move is aimed at. Only affects the log; the cartridge has no targeting in single battles.</summary>
public enum MoveTarget : byte
{
    Foe,
    Self,
}

/// <summary>
/// A move as loaded from the user's data. <see cref="Id"/> is its 1-based position in the data file;
/// Metronome picks by id, so the order matters for cartridge accuracy.
/// </summary>
public sealed record MoveData(
    byte Id,
    string Name,
    MoveEffect Effect,
    byte Power,
    CreatureType Type,
    byte AccuracyPercent,
    byte PP,
    MoveTag Tag,
    MoveTarget Target)
{
    /// <summary>Accuracy on the cartridge's 0–255 scale (<c>percent × 255 / 100</c>).</summary>
    public byte Accuracy => (byte)(AccuracyPercent * 255 / 100);

    /// <summary>PP with all three PP Ups applied.</summary>
    public byte MaxPP => GetMaxPP(3);

    /// <summary>PP with <paramref name="ppUps"/> (0–3) PP Ups applied.</summary>
    public byte GetMaxPP(int ppUps) => (byte)(PP + (ppUps * Math.Min(PP / 5, 7)));
}

public static class MoveTargets
{
    /// <summary>
    /// The target a move has unless the data says otherwise: self for effects that only change the
    /// user, the foe for everything else. SwitchAndTeleport is ambiguous (Teleport targets self),
    /// so set it in the data.
    /// </summary>
    public static MoveTarget Default(MoveEffect effect) => effect switch
    {
        MoveEffect.AttackUp1 or MoveEffect.AttackUp2 or MoveEffect.DefenseUp1 or MoveEffect.DefenseUp2
            or MoveEffect.EvasionUp1 or MoveEffect.SpecialUp1 or MoveEffect.SpecialUp2 or MoveEffect.SpeedUp2
            or MoveEffect.Bide or MoveEffect.FocusEnergy or MoveEffect.Haze or MoveEffect.Heal
            or MoveEffect.LightScreen or MoveEffect.Reflect or MoveEffect.Mist or MoveEffect.Metronome
            or MoveEffect.MirrorMove or MoveEffect.Splash or MoveEffect.Substitute => MoveTarget.Self,
        _ => MoveTarget.Foe,
    };
}
