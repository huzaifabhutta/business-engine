using Engine.Contracts.Security;

namespace App.Cloud.Online;

/// <summary>An invited person creates their account.</summary>
internal sealed record Join(
    Guid BusinessId, Guid SiteId, Guid UserId, SecretText Code, string SignInName, SecretText Password, SecretText SecondStep);
