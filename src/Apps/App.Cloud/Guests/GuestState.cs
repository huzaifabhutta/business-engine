namespace App.Cloud.Guests;

/// <summary>Everything that changes while a guest is there.</summary>
/// <param name="IsOpen">Whether orders are taken now.</param>
/// <param name="Requests">What waits for the staff, or was refused.</param>
/// <param name="Orders">The bills that this phone belongs to, the newest first.</param>
/// <param name="Calls">Who was called to this spot.</param>
/// <param name="IsPaused">Whether the staff first have to allow orders from this spot again.</param>
internal sealed record GuestState(
    bool IsOpen, IReadOnlyList<GuestRequestView> Requests, IReadOnlyList<GuestOrderView> Orders, IReadOnlyList<GuestCallView> Calls, bool IsPaused);
