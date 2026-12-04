using Gen1Battle.Data;

namespace Gen1Battle.Tests;

public class GameDataLoaderTests
{
    private const string Species = """{ "name": "Testmon", "types": ["Fire"], "baseStats": { "hp": 10, "attack": 10, "defense": 10, "speed": 10, "special": 10 } }""";
    private const string Move = """{ "name": "Hit", "type": "Normal", "power": 40, "accuracy": 100, "pp": 35 }""";

    [Fact]
    public void Loads_the_fixture_data()
    {
        GameData data = BattleTest.Data;

        SpeciesData spark = data.GetSpecies("Sparkmouse");
        Assert.Equal(1, spark.Id);
        Assert.Equal(CreatureType.Electric, spark.Type1);
        Assert.Equal(CreatureType.Electric, spark.Type2); // single type stored twice
        Assert.Equal(new Stats(35, 55, 30, 90, 50), spark.BaseStats);

        SpeciesData leaf = data.GetSpecies("leafling"); // case-insensitive
        Assert.Equal((CreatureType.Grass, CreatureType.Poison), (leaf.Type1, leaf.Type2));

        MoveData zap = data.GetMove("Zap");
        Assert.Equal(2, zap.Id);
        Assert.Equal(MoveEffect.ParalyzeChance1, zap.Effect);
        Assert.Equal(255, zap.Accuracy);
        Assert.Equal(48, zap.MaxPP);
        Assert.Equal(MoveTarget.Foe, zap.Target);

        MoveData bump = data.GetMove("Bump");
        Assert.Equal(242, bump.Accuracy); // 95 × 255 / 100
        Assert.Equal(56, bump.MaxPP);

        Assert.Equal(MoveTarget.Self, data.GetMove("Flop").Target);
        Assert.Equal(data.GetMove("Strain").Id, data.MoveId(MoveTag.Struggle));
        Assert.Equal(data.GetMove("Mind Wave").Id, data.MoveId(MoveTag.Psywave));
        Assert.Equal(0, new GameData([], [], new TypeChart([])).MoveId(MoveTag.Psywave));

        Assert.Equal(Effectiveness.SuperEffective, data.TypeChart.Get(CreatureType.Water, CreatureType.Fire));
        Assert.Equal(Effectiveness.Immune, data.TypeChart.Get(CreatureType.Ghost, CreatureType.Psychic));
        Assert.Equal(Effectiveness.Neutral, data.TypeChart.Get(CreatureType.Fire, CreatureType.Normal)); // not listed
        Assert.Equal(CreatureType.Fire, data.TypeChart.Matchups[0].Attacker); // order kept
        Assert.Equal(CreatureType.Ice, data.TypeChart.Matchups[0].Defender);
    }

    [Theory]
    [InlineData("""{ "species": [ { "name": "A", "types": ["Fire"] } ] }""", "baseStats")]
    [InlineData("""{ "species": [ { "name": "A", "types": [], "baseStats": {} } ] }""", "one or two types")]
    [InlineData("""{ "species": [ { "name": "A", "types": ["Fire"], "baseStats": { "hp": 0, "attack": 1, "defense": 1, "speed": 1, "special": 1 } } ] }""", "base hp")]
    [InlineData("""{ "species": [ { "name": "A", "types": ["Fairy"], "baseStats": {} } ] }""", "Invalid game data JSON")]
    [InlineData("""{ "species": [ SPECIES, SPECIES ] }""", "duplicate name")]
    [InlineData("""{ "moves": [ { "name": "X", "power": 40, "accuracy": 100, "pp": 35 } ] }""", "type is missing")]
    [InlineData("""{ "moves": [ { "name": "X", "type": "Normal", "power": 40, "accuracy": 101, "pp": 35 } ] }""", "accuracy")]
    [InlineData("""{ "moves": [ { "name": "X", "type": "Normal", "power": 40, "accuracy": 100, "pp": 0 } ] }""", "pp")]
    [InlineData("""{ "moves": [ { "name": "X", "type": "Normal", "power": 40, "accuracy": 100, "pp": 5, "effect": "Teleport" } ] }""", "Invalid game data JSON")]
    [InlineData("""{ "moves": [ { "name": "X", "type": "Normal", "power": 40, "accuracy": 100, "pp": 5, "tag": "Counter" }, { "name": "Y", "type": "Normal", "power": 40, "accuracy": 100, "pp": 5, "tag": "Counter" } ] }""", "tag Counter")]
    [InlineData("""{ "moves": [ { "name": "X", "type": "Normal", "power": 1, "accuracy": 100, "pp": 5, "effect": "SpecialDamage" } ] }""", "SpecialDamage")]
    [InlineData("""{ "moves": [ { "name": "X", "type": "Normal", "power": 1, "accuracy": 100, "pp": 5, "tag": "SonicBoom" } ] }""", "SpecialDamage")]
    [InlineData("""{ "moves": [ { "name": "X", "type": "Poison", "power": 0, "accuracy": 100, "pp": 5, "effect": "Sleep", "tag": "Toxic" } ] }""", "tag Toxic")]
    [InlineData("""{ "typeChart": [ { "attacker": "Fire", "defender": "Water", "multiplier": 4 } ] }""", "multiplier")]
    [InlineData("""{ "typeChart": [ { "attacker": "Fire", "defender": "Water", "multiplier": 0.5 }, { "attacker": "Fire", "defender": "Water", "multiplier": 2 } ] }""", "listed twice")]
    [InlineData("""{ "items": [ { "name": "X" } ] }""", "effect is missing")]
    [InlineData("""{ "items": [ { "name": "X", "effect": "HealHp", "amount": 0 } ] }""", "amount must be")]
    [InlineData("""{ "items": [ { "name": "X", "effect": "Revive", "amount": 20 } ] }""", "amount only goes with")]
    [InlineData("""not json""", "Invalid game data JSON")]
    public void Rejects_bad_data(string json, string message)
    {
        json = json.Replace("SPECIES", Species, StringComparison.Ordinal).Replace("MOVE", Move, StringComparison.Ordinal);
        GameDataException e = Assert.Throws<GameDataException>(() => GameDataLoader.Parse(json));
        Assert.Contains(message, e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Target_can_be_overridden()
    {
        GameData data = GameDataLoader.Parse("""
            { "moves": [ { "name": "Blink", "type": "Psychic", "power": 0, "accuracy": 100, "pp": 20, "effect": "SwitchAndTeleport", "target": "Self" } ] }
            """);
        Assert.Equal(MoveTarget.Self, data.GetMove("Blink").Target);
    }
}
