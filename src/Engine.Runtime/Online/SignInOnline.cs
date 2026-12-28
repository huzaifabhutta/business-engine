using Engine.Contracts.Commands;
using Engine.Contracts.Security;

namespace Engine.Runtime.Online;

/// <summary>Signs an owner in over the internet.</summary>
/// <param name="Password">Their password.</param>
/// <param name="SecondStep">What their authenticator app shows.</param>
public sealed record SignInOnline(SecretText Password, SecretText SecondStep) : ICommand<SignInResult>;
