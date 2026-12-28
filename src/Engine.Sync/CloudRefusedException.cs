namespace Engine.Sync;

/// <summary>The cloud was reached, but it does not accept the records.</summary>
/// <param name="code">The fixed code that the cloud gave.</param>
/// <param name="message">The explanation of the cloud.</param>
public sealed class CloudRefusedException(string code, string message) : Exception(message)
{
    /// <summary>The fixed code of the reason.</summary>
    public string Code { get; } = code;
}
