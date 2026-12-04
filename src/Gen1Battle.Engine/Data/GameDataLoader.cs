using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gen1Battle.Data;

public sealed class GameDataException : Exception
{
    public GameDataException(string message)
        : base(message)
    {
    }

    public GameDataException(string message, Exception inner)
        : base(message, inner)
    {
    }

    public GameDataException()
    {
    }
}

/// <summary>
/// Loads <see cref="GameData"/> from JSON. The format (see README):
/// <code>
/// {
///   "species":   [ { "name": "...", "types": ["Fire"], "baseStats": { "hp": 39, "attack": 52, "defense": 43, "speed": 65, "special": 50 } } ],
///   "moves":     [ { "name": "...", "type": "Normal", "power": 40, "accuracy": 100, "pp": 35, "effect": "None", "tag": "None", "target": "Foe" } ],
///   "typeChart": [ { "attacker": "Water", "defender": "Fire", "multiplier": 2 } ],
///   "items":     [ { "name": "...", "effect": "HealHp", "amount": 20 } ]
/// }
/// </code>
/// Ids are 1-based positions in the arrays. <c>effect</c>, <c>tag</c> and <c>target</c> are optional (<c>target</c> defaults from the effect).
/// So are <c>items</c> and an item's <c>amount</c> (all HP or PP if left out).
/// </summary>
public static class GameDataLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };

    public static GameData LoadFile(string path) => Parse(File.ReadAllText(path));

    public static GameData Parse(string json)
    {
        Root? root;
        try
        {
            root = JsonSerializer.Deserialize<Root>(json, Options);
        }
        catch (JsonException e)
        {
            throw new GameDataException($"Invalid game data JSON: {e.Message}", e);
        }

        if (root is null)
        {
            throw new GameDataException("Game data JSON is empty.");
        }

        return new GameData(
            BuildSpecies(root.Species ?? []),
            BuildMoves(root.Moves ?? []),
            BuildTypeChart(root.TypeChart ?? []),
            BuildItems(root.Items ?? []));
    }

    private static List<SpeciesData> BuildSpecies(List<SpeciesJson> list)
    {
        // Id 255 is left free so a byte can never overflow when counting species.
        Check(list.Count <= 254, "At most 254 species are supported.");
        var result = new List<SpeciesData>(list.Count);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < list.Count; i++)
        {
            SpeciesJson s = list[i];
            string where = $"species[{i}]";
            string name = RequireName(s.Name, where, names);
            Check(s.Types is { Count: 1 or 2 }, $"{where} ({name}): needs one or two types.");
            Check(s.BaseStats is not null, $"{where} ({name}): baseStats is missing.");
            BaseStatsJson b = s.BaseStats!;
            foreach ((string stat, int v) in new[] { ("hp", b.Hp), ("attack", b.Attack), ("defense", b.Defense), ("speed", b.Speed), ("special", b.Special) })
            {
                Check(v is >= 1 and <= 255, $"{where} ({name}): base {stat} must be 1–255.");
            }

            CreatureType t1 = s.Types![0];
            CreatureType t2 = s.Types.Count == 2 ? s.Types[1] : t1;
            var stats = new Stats((ushort)b.Hp, (ushort)b.Attack, (ushort)b.Defense, (ushort)b.Speed, (ushort)b.Special);
            result.Add(new SpeciesData((byte)(i + 1), name, t1, t2, stats));
        }

        return result;
    }

    private static List<MoveData> BuildMoves(List<MoveJson> list)
    {
        // Id 255 is reserved by the engine as a "skip turn" marker.
        Check(list.Count <= 254, "At most 254 moves are supported.");
        var result = new List<MoveData>(list.Count);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var tags = new HashSet<MoveTag>();
        for (int i = 0; i < list.Count; i++)
        {
            MoveJson m = list[i];
            string where = $"moves[{i}]";
            string name = RequireName(m.Name, where, names);
            Check(m.Type is not null, $"{where} ({name}): type is missing.");
            Check(m.Power is >= 0 and <= 255, $"{where} ({name}): power must be 0–255.");
            Check(m.Accuracy is >= 0 and <= 100, $"{where} ({name}): accuracy must be 0–100.");
            Check(m.PP is >= 1 and <= 40, $"{where} ({name}): pp must be 1–40.");
            Check(m.Tag == MoveTag.None || tags.Add(m.Tag), $"{where} ({name}): tag {m.Tag} is already used by another move.");
            bool setDamageTag = m.Tag is MoveTag.SonicBoom or MoveTag.DragonRage or MoveTag.SeismicToss or MoveTag.NightShade or MoveTag.Psywave;
            Check(setDamageTag == (m.Effect == MoveEffect.SpecialDamage), $"{where} ({name}): effect SpecialDamage goes with exactly the tags SonicBoom, DragonRage, SeismicToss, NightShade and Psywave.");
            Check(m.Tag != MoveTag.Toxic || m.Effect == MoveEffect.Poison, $"{where} ({name}): tag Toxic needs effect Poison.");
            Check(m.Tag != MoveTag.Rest || m.Effect == MoveEffect.Heal, $"{where} ({name}): tag Rest needs effect Heal.");
            Check(m.Tag != MoveTag.Dig || m.Effect == MoveEffect.Charge, $"{where} ({name}): tag Dig needs effect Charge.");
            result.Add(new MoveData((byte)(i + 1), name, m.Effect, (byte)m.Power, m.Type!.Value, (byte)m.Accuracy, (byte)m.PP, m.Tag, m.Target ?? MoveTargets.Default(m.Effect)));
        }

        return result;
    }

    private static TypeChart BuildTypeChart(List<MatchupJson> list)
    {
        var result = new List<TypeMatchup>(list.Count);
        var seen = new HashSet<(CreatureType, CreatureType)>();
        for (int i = 0; i < list.Count; i++)
        {
            MatchupJson m = list[i];
            string where = $"typeChart[{i}]";
            Check(m.Attacker is not null && m.Defender is not null, $"{where}: attacker and defender are required.");
            Check(seen.Add((m.Attacker!.Value, m.Defender!.Value)), $"{where}: {m.Attacker} → {m.Defender} is listed twice.");
            Effectiveness e = m.Multiplier switch
            {
                0 => Effectiveness.Immune,
                0.5 => Effectiveness.NotVeryEffective,
                2 => Effectiveness.SuperEffective,
                _ => throw new GameDataException($"{where}: multiplier must be 0, 0.5 or 2."),
            };
            result.Add(new TypeMatchup(m.Attacker.Value, m.Defender.Value, e));
        }

        return new TypeChart(result);
    }

    private static List<ItemData> BuildItems(List<ItemJson> list)
    {
        Check(list.Count <= 254, "At most 254 items are supported.");
        var result = new List<ItemData>(list.Count);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < list.Count; i++)
        {
            ItemJson item = list[i];
            string where = $"items[{i}]";
            string name = RequireName(item.Name, where, names);
            Check(item.Effect is not null, $"{where} ({name}): effect is missing.");
            Check(item.Amount is null or (>= 1 and <= 255), $"{where} ({name}): amount must be 1–255.");
            Check(
                item.Amount is null || item.Effect is ItemEffect.HealHp or ItemEffect.RestorePP or ItemEffect.RestoreAllPP,
                $"{where} ({name}): amount only goes with effects HealHp, RestorePP and RestoreAllPP.");
            result.Add(new ItemData((byte)(i + 1), name, item.Effect!.Value, (byte)(item.Amount ?? 0)));
        }

        return result;
    }

    private static string RequireName(string? name, string where, HashSet<string> names)
    {
        Check(!string.IsNullOrWhiteSpace(name), $"{where}: name is missing.");
        Check(names.Add(name!), $"{where}: duplicate name '{name}'.");
        return name!;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new GameDataException(message);
        }
    }

    // JSON shapes. Numbers are read as int so out-of-range values give a clear error.
    private sealed class Root
    {
        public List<SpeciesJson>? Species { get; set; }

        public List<MoveJson>? Moves { get; set; }

        public List<MatchupJson>? TypeChart { get; set; }

        public List<ItemJson>? Items { get; set; }
    }

    private sealed class SpeciesJson
    {
        public string? Name { get; set; }

        public List<CreatureType>? Types { get; set; }

        public BaseStatsJson? BaseStats { get; set; }
    }

    private sealed class BaseStatsJson
    {
        public int Hp { get; set; }

        public int Attack { get; set; }

        public int Defense { get; set; }

        public int Speed { get; set; }

        public int Special { get; set; }
    }

    private sealed class MoveJson
    {
        public string? Name { get; set; }

        public CreatureType? Type { get; set; }

        public int Power { get; set; }

        public int Accuracy { get; set; }

        public int PP { get; set; }

        public MoveEffect Effect { get; set; }

        public MoveTag Tag { get; set; }

        public MoveTarget? Target { get; set; }
    }

    private sealed class ItemJson
    {
        public string? Name { get; set; }

        public ItemEffect? Effect { get; set; }

        public int? Amount { get; set; }
    }

    private sealed class MatchupJson
    {
        public CreatureType? Attacker { get; set; }

        public CreatureType? Defender { get; set; }

        public double Multiplier { get; set; }
    }
}
