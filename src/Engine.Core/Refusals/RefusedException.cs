namespace Engine.Core.Refusals;

/// <summary>
/// The engine will not do what was asked, for a reason the user can understand. Throwing it cancels the whole command.
/// </summary>
/// <param name="code">Never changes, so programs can rely on it. For example "tax.rate-missing".</param>
/// <param name="message">Explains the reason to a person.</param>
public sealed class RefusedException(string code, string message) : Exception(message)
{
    /// <summary>The fixed code of the reason.</summary>
    public string Code { get; } = code;
}
