namespace Engine.Contracts.Security;

/// <summary>The answer to <see cref="SignIn"/>.</summary>
/// <param name="Status">Whether it worked.</param>
/// <param name="Code">Proves later that this person is signed in. It is given once, and a repeated command shows only stars.</param>
/// <param name="Until">When they must sign in again, or when a lock ends.</param>
public sealed record SignInResult(SignInStatus Status, SecretText? Code, DateTimeOffset? Until);
