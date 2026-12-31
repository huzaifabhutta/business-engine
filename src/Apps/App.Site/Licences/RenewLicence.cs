using Engine.Contracts.Commands;

namespace App.Site.Licences;

/// <summary>Asks for a new licence now instead of tomorrow, for example after a payment. What comes of it is in the state of the parts.</summary>
public sealed record RenewLicence : ICommand<bool>;
