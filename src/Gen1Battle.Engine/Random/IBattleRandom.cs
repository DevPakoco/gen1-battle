namespace Gen1Battle.Random;

/// <summary>
/// The battle's source of random bytes. Every roll the engine makes is one <see cref="Next"/> call,
/// in the order listed in docs/mechanics.md. Engine code never uses <see cref="System.Random"/>.
/// </summary>
public interface IBattleRandom
{
    byte Next();
}
