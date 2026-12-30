namespace App.Cloud.Online;

/// <summary>What an invited person sees.</summary>
/// <param name="BusinessName">The business.</param>
/// <param name="Name">Their name.</param>
/// <param name="Language">The language of the site.</param>
/// <param name="Secret">What they put into their authenticator app.</param>
internal sealed record InvitationAnswer(string BusinessName, string Name, string Language, string Secret);
