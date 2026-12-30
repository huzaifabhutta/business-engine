namespace App.Desk.Parts;

/// <summary>Whether this window is in the sandbox, and the switch between real sales and the sandbox.</summary>
/// <param name="IsSandbox">Whether its sales are only tests.</param>
/// <param name="Notice">What to say as long as it is, or null.</param>
/// <param name="Live">What real sales are called.</param>
/// <param name="Sandbox">What the sandbox is called.</param>
/// <param name="HasChoice">Whether it can change to the other one now.</param>
public sealed record EnvironmentInfo(bool IsSandbox, string? Notice, string Live, string Sandbox, bool HasChoice);
