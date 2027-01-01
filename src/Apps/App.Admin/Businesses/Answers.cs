namespace App.Admin.Businesses;

/// <summary>A key that is shown once.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteId">The branch.</param>
/// <param name="Key">Such as "K7QF-MXP2-RTAB-22YH".</param>
/// <param name="EndsAt">Until when it works.</param>
internal sealed record KeyAnswer(Guid BusinessId, Guid SiteId, string Key, DateTimeOffset EndsAt);

/// <summary>A link for the owner that works once.</summary>
/// <param name="Link">The complete address, or only its end if the address of the online service is not known.</param>
/// <param name="EndsAt">Until when it works.</param>
internal sealed record LinkAnswer(string Link, DateTimeOffset EndsAt);

/// <summary>Something that our team should look at.</summary>
/// <param name="Code">Such as "payment.late" or a warning of the site.</param>
/// <param name="Site">The name of the branch, or null if it is about the business.</param>
/// <param name="Count">How many, or how many days.</param>
internal sealed record Need(string Code, string? Site, long Count);

/// <summary>A business in the list.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="Name">Its name.</param>
/// <param name="OwnerName">The owner, or null if nobody wrote it down.</param>
/// <param name="Phone">Their phone number.</param>
/// <param name="Sites">Its branches.</param>
/// <param name="PaidUntil">The last day that is paid, or null before the first real sale.</param>
/// <param name="IsFree">Whether it never paid, so that these are the free days.</param>
/// <param name="LastBackupAt">When something last arrived online from the branch that is the furthest behind, or null if no computer is connected.</param>
/// <param name="Needs">What to look at, with the most important first.</param>
internal sealed record BusinessRow(Guid BusinessId, string Name, string? OwnerName, string? Phone, IReadOnlyList<SiteRow> Sites, DateOnly? PaidUntil, bool IsFree, DateTimeOffset? LastBackupAt, IReadOnlyList<Need> Needs);

/// <summary>A branch in the list.</summary>
/// <param name="SiteId">The branch.</param>
/// <param name="Name">Its name.</param>
/// <param name="IsConnected">Whether a computer is connected.</param>
/// <param name="Version">The version of the program there, or null if nobody knows it.</param>
internal sealed record SiteRow(Guid SiteId, string Name, bool IsConnected, string? Version);

/// <summary>A branch.</summary>
/// <param name="SiteId">The branch.</param>
/// <param name="Name">Its name.</param>
/// <param name="Address">Its address.</param>
/// <param name="IsConnected">Whether a computer is connected.</param>
/// <param name="HasRecords">Whether it sent real records, so that only a replacement can take its place.</param>
/// <param name="KeyEndsAt">Until when the last licence key works, or null.</param>
/// <param name="Version">The version of the program there.</param>
/// <param name="LastBackupAt">When something last arrived online.</param>
/// <param name="IsStopped">Whether the licence was stopped.</param>
/// <param name="Errors">How many errors its computer had in the last day.</param>
/// <param name="WaitingInvoices">How many invoices wait for the tax authority.</param>
/// <param name="HasRecoveryKey">Whether the key of its backups is here.</param>
internal sealed record BranchAnswer(
    Guid SiteId, string Name, string Address, bool IsConnected, bool HasRecords, DateTimeOffset? KeyEndsAt, string? Version, DateTimeOffset? LastBackupAt, bool IsStopped, long Errors,
    long WaitingInvoices, bool HasRecoveryKey);

/// <summary>What opens the backups of a branch.</summary>
/// <param name="Key">Such as "K7QFM-XP2RT-AB22Y-H9KDW-3YBLE".</param>
/// <param name="Since">Since when it is known here. Older files need the key from their own time.</param>
internal sealed record RecoveryKeyAnswer(string Key, DateTimeOffset Since);

/// <summary>What a business paid once.</summary>
/// <param name="Amount">In rupees.</param>
/// <param name="Way">How.</param>
/// <param name="PaidOn">On which day.</param>
/// <param name="PaidUntil">The last day that was paid then.</param>
/// <param name="Note">What else should be known.</param>
/// <param name="RecordedBy">Who recorded it.</param>
internal sealed record PaymentAnswer(decimal Amount, string Way, DateOnly PaidOn, DateOnly PaidUntil, string Note, string RecordedBy);

/// <summary>Everything on the page of one business.</summary>
/// <param name="Business">What the list says too.</param>
/// <param name="Sites">Its branches.</param>
/// <param name="Payments">What it paid, with the newest first. Support does not see this.</param>
/// <param name="HasOwnerJoined">Whether an owner can sign in online.</param>
internal sealed record BusinessAnswer(BusinessRow Business, IReadOnlyList<BranchAnswer> Sites, IReadOnlyList<PaymentAnswer> Payments, bool HasOwnerJoined);
