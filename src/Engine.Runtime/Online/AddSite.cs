using Engine.Contracts.Commands;
using Engine.Runtime.Settings;

namespace Engine.Runtime.Online;

/// <summary>Our team adds another site to a business that has one already. It never has an address in the API of owners or sites.</summary>
/// <param name="Settings">What the site begins with. Its owner is one who has a site already, so that they see both.</param>
public sealed record AddSite(SiteSettings Settings) : ICommand<ConnectionCode>;
