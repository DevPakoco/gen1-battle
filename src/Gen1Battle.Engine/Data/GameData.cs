namespace Gen1Battle.Data;

/// <summary>Species, moves, type chart and items for a battle. Load with <see cref="GameDataLoader"/>.</summary>
public sealed class GameData
{
    private readonly Dictionary<string, SpeciesData> _speciesByName;
    private readonly Dictionary<string, MoveData> _movesByName;
    private readonly Dictionary<MoveTag, MoveData> _movesByTag;
    private readonly Dictionary<string, ItemData> _itemsByName;

    public GameData(IReadOnlyList<SpeciesData> species, IReadOnlyList<MoveData> moves, TypeChart typeChart, IReadOnlyList<ItemData>? items = null)
    {
        Species = species;
        Moves = moves;
        TypeChart = typeChart;
        Items = items ?? [];
        _speciesByName = species.ToDictionary(s => s.Name, StringComparer.OrdinalIgnoreCase);
        _movesByName = moves.ToDictionary(m => m.Name, StringComparer.OrdinalIgnoreCase);
        _movesByTag = moves.Where(m => m.Tag != MoveTag.None).ToDictionary(m => m.Tag);
        _itemsByName = Items.ToDictionary(i => i.Name, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>All species; <c>Species[id - 1]</c> has id <c>id</c>.</summary>
    public IReadOnlyList<SpeciesData> Species { get; }

    /// <summary>All moves; <c>Moves[id - 1]</c> has id <c>id</c>.</summary>
    public IReadOnlyList<MoveData> Moves { get; }

    public TypeChart TypeChart { get; }

    /// <summary>All items; <c>Items[id - 1]</c> has id <c>id</c>.</summary>
    public IReadOnlyList<ItemData> Items { get; }

    public SpeciesData GetSpecies(byte id) => Species[id - 1];

    public MoveData GetMove(byte id) => Moves[id - 1];

    public ItemData GetItem(byte id) => Items[id - 1];

    public SpeciesData GetSpecies(string name) =>
        _speciesByName.TryGetValue(name, out SpeciesData? s) ? s : throw new KeyNotFoundException($"Unknown species '{name}'.");

    public MoveData GetMove(string name) =>
        _movesByName.TryGetValue(name, out MoveData? m) ? m : throw new KeyNotFoundException($"Unknown move '{name}'.");

    public ItemData GetItem(string name) =>
        _itemsByName.TryGetValue(name, out ItemData? i) ? i : throw new KeyNotFoundException($"Unknown item '{name}'.");

    /// <summary>The move with this tag, or null if the data set has none.</summary>
    public MoveData? FindMove(MoveTag tag) => _movesByTag.GetValueOrDefault(tag);

    /// <summary>Id of the move with this tag, or 0 if the data set has none.</summary>
    public byte MoveId(MoveTag tag) => FindMove(tag)?.Id ?? 0;
}
