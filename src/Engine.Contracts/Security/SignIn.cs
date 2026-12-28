using Engine.Contracts.Commands;

namespace Engine.Contracts.Security;

/// <summary>Signs in the person who is named as the sender. A wrong PIN is an answer, not an error, so that it is counted.</summary>
/// <param name="Pin">What they typed.</param>
public sealed record SignIn(SecretText Pin) : ICommand<SignInResult>;
