using Engine.Contracts.Security;

namespace App.Cloud.Online;

/// <summary>An owner signs in.</summary>
internal sealed record SignInWithPassword(string SignInName, SecretText Password, SecretText SecondStep);
