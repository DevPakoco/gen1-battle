namespace Gen1Battle.Tests;

/// <summary>The pokeyellow routine a test checks, e.g. <c>core.asm:CriticalHitTest</c>.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class SourceAttribute(string routine) : Attribute
{
    public string Routine { get; } = routine;
}

/// <summary>The test this one was ported from, e.g. <c>pkmn/engine gen1/test.zig: Counter effect</c>.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class PortedFromAttribute(string test) : Attribute
{
    public string Test { get; } = test;
}
