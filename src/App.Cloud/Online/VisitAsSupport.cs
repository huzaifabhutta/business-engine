using Engine.Contracts.Security;

namespace App.Cloud.Online;

/// <summary>A member of support opens a business.</summary>
internal sealed record VisitAsSupport(SecretText Key, SecretText Code, string Reason);
