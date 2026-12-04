namespace Gen1Battle.Data;

/// <summary>What an item does. Names in brackets are the original items.</summary>
public enum ItemEffect : byte
{
    /// <summary>Restores <see cref="ItemData.Amount"/> HP (Potion, Max Potion).</summary>
    HealHp,
    /// <summary>Restores all HP and cures any status (Full Restore).</summary>
    FullRestore,
    CurePoison,
    CureBurn,
    CureFreeze,
    CureSleep,
    CureParalysis,
    /// <summary>Cures any status (Full Heal).</summary>
    CureAny,
    /// <summary>Brings back a fainted creature with half its HP.</summary>
    Revive,
    /// <summary>Brings back a fainted creature with all its HP.</summary>
    MaxRevive,
    /// <summary>Restores <see cref="ItemData.Amount"/> PP of one move (Ether, Max Ether).</summary>
    RestorePP,
    /// <summary>Restores <see cref="ItemData.Amount"/> PP of every move (Elixir, Max Elixir).</summary>
    RestoreAllPP,
    XAttack,
    XDefend,
    XSpeed,
    XSpecial,
    /// <summary>The user's moves skip the accuracy roll until it leaves.</summary>
    XAccuracy,
    /// <summary>The same protection as Mist.</summary>
    GuardSpec,
    /// <summary>The same as Focus Energy, with the same bug: it lowers the critical hit rate.</summary>
    DireHit,
    /// <summary>Wakes up every creature of both players. Never used up.</summary>
    PokeFlute,
}

/// <summary>
/// An item as loaded from the user's data. <see cref="Id"/> is its 1-based position in the data file.
/// </summary>
/// <param name="Id">1-based position in the data file.</param>
/// <param name="Name">Name, used to look it up.</param>
/// <param name="Effect">What it does.</param>
/// <param name="Amount">HP or PP restored; 0 restores all of it. Only for HealHp, RestorePP and RestoreAllPP.</param>
public sealed record ItemData(byte Id, string Name, ItemEffect Effect, byte Amount);
