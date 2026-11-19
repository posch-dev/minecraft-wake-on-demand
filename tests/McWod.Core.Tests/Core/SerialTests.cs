namespace McWod.Core.Tests;

/// <summary>tests that need a port free right after closing it: run alone, a child process started
/// by a parallel test inherits every open socket until its exec.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SerialTests
{
    /// <summary>for [Collection].</summary>
    public const string Name = "serial";
}
