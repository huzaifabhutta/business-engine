namespace Engine.Contracts.Commands;

/// <summary>The engine did not carry out a command, for a reason the user can understand. Nothing was changed.</summary>
/// <param name="code">Never changes, so programs can rely on it. For example "bill.empty".</param>
/// <param name="message">Explains the reason to a person.</param>
/// <param name="cause">Where it came from.</param>
public sealed class CommandRefusedException(string code, string message, Exception? cause = null) : Exception(message, cause)
{
    /// <summary>The fixed code of the reason.</summary>
    public string Code { get; } = code;
}
