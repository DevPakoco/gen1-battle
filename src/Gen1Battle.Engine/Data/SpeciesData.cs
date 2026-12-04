namespace Gen1Battle.Data;

/// <summary>
/// A species as loaded from the user's data. <see cref="Id"/> is its 1-based position in the data
/// file. A single-type species has <see cref="Type2"/> equal to <see cref="Type1"/>, as on the cartridge.
/// </summary>
public sealed record SpeciesData(byte Id, string Name, CreatureType Type1, CreatureType Type2, Stats BaseStats)
{
    public bool HasType(CreatureType type) => Type1 == type || Type2 == type;
}
