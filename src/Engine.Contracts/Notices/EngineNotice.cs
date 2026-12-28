namespace Engine.Contracts.Notices;

/// <summary>Something the operator should know, although the work went on.</summary>
/// <param name="Code">Never changes, so programs can rely on it.</param>
/// <param name="Message">Explains it to a person.</param>
public sealed record EngineNotice(string Code, string Message);
