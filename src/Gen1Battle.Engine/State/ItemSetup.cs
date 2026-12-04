namespace Gen1Battle.State;

/// <summary>An item in a player's bag when creating a battle. The item is looked up by name in the game data.</summary>
public sealed record ItemSetup(string Item, byte Count = 1);
