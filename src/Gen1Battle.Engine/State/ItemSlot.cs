namespace Gen1Battle.State;

/// <summary>An item in a player's bag and how many are left.</summary>
public record struct ItemSlot(byte Id, byte Count);
