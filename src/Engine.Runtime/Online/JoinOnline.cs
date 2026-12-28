using Engine.Contracts.Commands;
using Engine.Contracts.Security;

namespace Engine.Runtime.Online;

/// <summary>An invited person creates their account and is signed in.</summary>
/// <param name="Invitation">The code of their link.</param>
/// <param name="SignInName">The name that they choose, such as their email address or phone number.</param>
/// <param name="Password">Their password.</param>
/// <param name="SecondStep">What their authenticator app shows, which proves that it works.</param>
public sealed record JoinOnline(SecretText Invitation, string SignInName, SecretText Password, SecretText SecondStep) : ICommand<SignInResult>;
