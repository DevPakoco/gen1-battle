using Gen1Battle.Data;

namespace Gen1Battle.State;

/// <summary>
/// The in-battle copy of the active creature: modified stats, current species/types (Transform and
/// Conversion change them), stages, volatiles and current moves (Mimic and Transform change them).
/// Struct members are returned by reference so their fields can be changed in place.
/// </summary>
public sealed class ActiveCreature
{
    private Stats _stats;
    private Boosts _boosts;
    private Volatiles _volatiles;

    /// <summary>Modified stats.</summary>
    public ref Stats Stats => ref _stats;

    /// <summary>Null before the battle starts.</summary>
    public SpeciesData? Species { get; set; }

    public CreatureType Type1 { get; set; }

    public CreatureType Type2 { get; set; }

    public ref Boosts Boosts => ref _boosts;

    public ref Volatiles Volatiles => ref _volatiles;

    public MoveSlot[] Moves { get; } = new MoveSlot[4];

    public bool HasType(CreatureType type) => Type1 == type || Type2 == type;
}
