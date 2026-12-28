namespace Engine.Core.Tests;

/// <summary>Speed tests run alone, after all others. Otherwise they would measure waiting for a free processor.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SpeedTests
{
    public const string Name = "Speed";
}
