// Ratio table ported from pkmn/engine src/lib/gen1/mechanics.zig `BOOSTS` (MIT, Copyright (c)
// 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
namespace Gen1Battle.Rules;

/// <summary>Stat stage multipliers (−6 to +6) as numerator/denominator pairs.</summary>
internal static class StatStages
{
    private static readonly (byte Num, byte Den)[] Ratios =
    [
        (25, 100), // -6
        (28, 100), // -5
        (33, 100), // -4
        (40, 100), // -3
        (50, 100), // -2
        (66, 100), // -1
        (1, 1),    //  0
        (15, 10),  // +1
        (2, 1),    // +2
        (25, 10),  // +3
        (3, 1),    // +4
        (35, 10),  // +5
        (4, 1),    // +6
    ];

    /// <summary><paramref name="value"/> × ratio for <paramref name="stage"/>, rounded down.</summary>
    public static int Apply(int value, int stage)
    {
        (byte num, byte den) = Ratios[stage + 6];
        return value * num / den;
    }
}
