namespace Gen1Battle.Data;

/// <summary>Species, moves and type chart for a battle. Load with <see cref="GameDataLoader"/>.</summary>
public sealed class GameData
{
    private readonly Dictionary<string, SpeciesData> _speciesByName;
    private readonly Dictionary<string, MoveData> _movesByName;
    private readonly Dictionary<MoveTag, MoveData> _movesByTag;

    public GameData(IReadOnlyList<SpeciesData> species, IReadOnlyList<MoveData> moves, TypeChart typeChart)
    {
        Species = species;
        Moves = moves;
        TypeChart = typeChart;
        _speciesByName = species.ToDictionary(s => s.Name, StringComparer.OrdinalIgnoreCase);
        _movesByName = moves.ToDictionary(m => m.Name, StringComparer.OrdinalIgnoreCase);
        _movesByTag = moves.Where(m => m.Tag != MoveTag.None).ToDictionary(m => m.Tag);
    }

    /// <summary>All species; <c>Species[id - 1]</c> has id <c>id</c>.</summary>
    public IReadOnlyList<SpeciesData> Species { get; }

    /// <summary>All moves; <c>Moves[id - 1]</c> has id <c>id</c>.</summary>
    public IReadOnlyList<MoveData> Moves { get; }

    public TypeChart TypeChart { get; }

    public SpeciesData GetSpecies(byte id) => Species[id - 1];

    public MoveData GetMove(byte id) => Moves[id - 1];

    public SpeciesData GetSpecies(string name) =>
        _speciesByName.TryGetValue(name, out SpeciesData? s) ? s : throw new KeyNotFoundException($"Unknown species '{name}'.");

    public MoveData GetMove(string name) =>
        _movesByName.TryGetValue(name, out MoveData? m) ? m : throw new KeyNotFoundException($"Unknown move '{name}'.");

    /// <summary>The move with this tag, or null if the data set has none.</summary>
    public MoveData? FindMove(MoveTag tag) => _movesByTag.GetValueOrDefault(tag);

    /// <summary>Id of the move with this tag, or 0 if the data set has none.</summary>
    public byte MoveId(MoveTag tag) => FindMove(tag)?.Id ?? 0;
}
