namespace Gen1Battle.Logging;

/// <summary>
/// Bugs that broke the original games. A desync is when the two Game Boys of a link battle stop agreeing; the engine
/// then does what happens on the Game Boy of the player whose creature caused it. The numbers never change, so they
/// can be saved.
/// </summary>
public enum FatalGlitch : byte
{
    /// <summary>
    /// Desync. Counter was used, but only one of the foe's last selected move and last used move can be countered.
    /// The last used move decides.
    /// </summary>
    CounterDesync = 1,

    /// <summary>Desync. Psywave rolled 0 damage. It rolls again.</summary>
    PsywaveDesync = 2,

    /// <summary>
    /// Desync. The foe fainted while the creature was storing damage with Bide. It keeps part of the damage.
    /// </summary>
    BideDesync = 3,

    /// <summary>Desync. The creature thawed just before its turn. It uses the move its player selected last.</summary>
    ThawDesync = 4,

    /// <summary>
    /// Desync. The creature thawed just before its turn, with no last selected move to use. It does nothing.
    /// </summary>
    ThawWithoutMove = 5,

    /// <summary>
    /// Desync. The foe switched out of a trapping move that was called by Mirror Move. The trapping move goes on.
    /// </summary>
    MirrorMoveDesync = 6,

    /// <summary>Freeze. The target's Defense or Special counted as 0. It counts as 1.</summary>
    DivisionByZero = 7,

    /// <summary>Freeze. Psywave was used at level 1. It deals 1 damage.</summary>
    PsywaveFreeze = 8,

    /// <summary>Freeze. Disable found PP only in the target's empty move slots. It fails.</summary>
    DisableFreeze = 9,

    /// <summary>
    /// Freeze. The creature had no move left, but PP in an empty move slot kept it from using Struggle. It uses Struggle.
    /// </summary>
    StruggleFreeze = 10,
}
