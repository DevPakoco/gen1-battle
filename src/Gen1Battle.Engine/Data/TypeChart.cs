namespace Gen1Battle.Data;

/// <summary>Damage multiplier ×10, as the cartridge stores it.</summary>
public enum Effectiveness : byte
{
    Immune = 0,
    NotVeryEffective = 5,
    Neutral = 10,
    SuperEffective = 20,
}

public readonly record struct TypeMatchup(CreatureType Attacker, CreatureType Defender, Effectiveness Effectiveness);

/// <summary>
/// The type chart. Only non-neutral pairs are listed. The order is kept: the cartridge applies the
/// matchups in table order, which matters for rounding with dual types ("type precedence").
/// </summary>
public sealed class TypeChart
{
    private readonly Effectiveness[,] _lookup;

    public TypeChart(IReadOnlyList<TypeMatchup> matchups)
    {
        Matchups = matchups;
        int n = Enum.GetValues<CreatureType>().Length;
        _lookup = new Effectiveness[n, n];
        for (int a = 0; a < n; a++)
        {
            for (int d = 0; d < n; d++)
            {
                _lookup[a, d] = Effectiveness.Neutral;
            }
        }

        foreach (TypeMatchup m in matchups)
        {
            _lookup[(int)m.Attacker, (int)m.Defender] = m.Effectiveness;
        }
    }

    /// <summary>The non-neutral matchups in table order.</summary>
    public IReadOnlyList<TypeMatchup> Matchups { get; }

    public Effectiveness Get(CreatureType attacker, CreatureType defender) => _lookup[(int)attacker, (int)defender];
}
