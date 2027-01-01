namespace Engine.Storage.Team;

/// <summary>Whom to call about a business.</summary>
/// <param name="OwnerName">The owner.</param>
/// <param name="Phone">Their phone number.</param>
public sealed record BusinessContact(string OwnerName, string Phone);

/// <summary>What a business paid for the program.</summary>
/// <param name="PaymentId">The ID.</param>
/// <param name="BusinessId">Who paid.</param>
/// <param name="AmountPaisa">How much. It is negative when it corrects an earlier one.</param>
/// <param name="Way">How it was paid, such as "Bank".</param>
/// <param name="PaidOn">On which day.</param>
/// <param name="PaidUntil">The last day that is paid since then.</param>
/// <param name="Note">What else should be known, or nothing.</param>
/// <param name="MemberId">Who recorded it.</param>
/// <param name="RecordedAt">When.</param>
public sealed record LicencePayment(
    Guid PaymentId, Guid BusinessId, long AmountPaisa, string Way, DateOnly PaidOn, DateOnly PaidUntil, string Note, Guid MemberId, DateTimeOffset RecordedAt);

/// <summary>Something that somebody of our team did.</summary>
/// <param name="MemberId">Who, or null for the command on the server.</param>
/// <param name="MemberName">Their name at that time.</param>
/// <param name="Action">What, such as "payment.recorded".</param>
/// <param name="BusinessId">For which business, or null.</param>
/// <param name="SiteId">For which of its sites, or null.</param>
/// <param name="DetailsJson">What else belongs to it. It never has a key or a password in it.</param>
/// <param name="DoneAt">When.</param>
public sealed record TeamAction(Guid? MemberId, string MemberName, string Action, Guid? BusinessId, Guid? SiteId, string DetailsJson, DateTimeOffset DoneAt);
