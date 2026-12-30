namespace Engine.Runtime.Online;

/// <summary>Something that one person did and an owner should notice.</summary>
/// <param name="Person">Who.</param>
/// <param name="Kind">What, such as "Cancellation".</param>
/// <param name="Count">How often.</param>
/// <param name="Amount">How much money it was about.</param>
/// <param name="Approver">Who allowed it, if they could not do it alone.</param>
public sealed record NightNotice(string Person, string Kind, int Count, decimal Amount, string? Approver);
