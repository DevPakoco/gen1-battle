namespace Gen1Battle.State;

/// <summary>A move and its remaining PP. <see cref="Id"/> 0 means the slot is empty.</summary>
public record struct MoveSlot(byte Id, byte PP)
{
    public readonly bool IsEmpty => Id == 0;
}
