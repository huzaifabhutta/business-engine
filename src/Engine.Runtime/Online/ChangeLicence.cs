using Engine.Contracts.Commands;
using Engine.Core.Licences;

namespace Engine.Runtime.Online;

/// <summary>Notes what was agreed about the licence of a site. Only support does this, with the program of the cloud. It never has an address in the API.</summary>
/// <param name="PaidUntil">The last paid day, or null if that does not change.</param>
/// <param name="IsStopped">Whether the licence is no longer renewed, or null if that does not change.</param>
public sealed record ChangeLicence(DateOnly? PaidUntil, bool? IsStopped) : ICommand<LicenceTerms>;
