using Engine.Runtime.Requests;

namespace App.Cloud.Guests;

/// <summary>Something that the guest sent, and which is not on the bill yet.</summary>
/// <param name="OrderId">The order.</param>
/// <param name="State">What the staff said.</param>
/// <param name="AnswerBy">When the guest knows at the latest.</param>
/// <param name="Reason">Why not.</param>
/// <param name="Lines">What it was.</param>
internal sealed record GuestRequestView(Guid OrderId, RequestState State, DateTimeOffset AnswerBy, string? Reason, IReadOnlyList<GuestLine> Lines);
