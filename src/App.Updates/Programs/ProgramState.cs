namespace App.Updates.Programs;

/// <summary>Which version is used on this computer.</summary>
/// <param name="Current">The version that starts, for example "1.2.0".</param>
public sealed record ProgramState(string Current)
{
    /// <summary>The version that was used before. It stays on the disk.</summary>
    public string? Previous { get; init; }

    /// <summary>The version that is being tried just now. If it is still here at a start, the power failed in the middle.</summary>
    public string? Trying { get; init; }

    /// <summary>The versions during whose trial the computer stopped, once for each time.</summary>
    public IReadOnlyList<string> Cuts { get; init; } = [];

    /// <summary>Versions that did not start on this computer, or that were refused. They are not tried again.</summary>
    public IReadOnlyList<string> Failed { get; init; } = [];
}
