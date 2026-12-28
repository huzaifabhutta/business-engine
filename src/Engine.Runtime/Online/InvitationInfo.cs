using Engine.Contracts.Security;

namespace Engine.Runtime.Online;

/// <summary>What an invited person sees before they join.</summary>
/// <param name="BusinessName">The business.</param>
/// <param name="Name">Their own name.</param>
/// <param name="Language">The language of the site.</param>
/// <param name="Secret">What they put into their authenticator app.</param>
public sealed record InvitationInfo(string BusinessName, string Name, string Language, SecretText Secret);
