using Engine.Contracts.Commands;

namespace Engine.Runtime.Online;

/// <summary>Our team gives the computer of a site a code. An older one ends. It never has an address in the API of owners or sites.</summary>
/// <param name="IsReplacement">Whether another computer takes the place of the one that sent records. It must be said, so that nobody replaces one by mistake.</param>
public sealed record GiveConnectionCode(bool IsReplacement) : ICommand<ConnectionCode>;
