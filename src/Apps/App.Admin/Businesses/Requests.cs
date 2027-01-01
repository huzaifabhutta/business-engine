namespace App.Admin.Businesses;

/// <summary>Names one business.</summary>
/// <param name="BusinessId">The business.</param>
internal sealed record OneBusiness(Guid BusinessId);

/// <summary>Names one site.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteId">The site.</param>
internal sealed record OneSite(Guid BusinessId, Guid SiteId);

/// <summary>Changes whom to call.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="OwnerName">The owner.</param>
/// <param name="Phone">Their phone number.</param>
internal sealed record ChangeContact(Guid BusinessId, string OwnerName, string Phone);

/// <summary>Adds another branch.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteName">The name of the branch.</param>
/// <param name="SiteCode">The beginning of its invoice numbers.</param>
/// <param name="Address">Its address on receipts.</param>
/// <param name="Area">Who receives its sales tax.</param>
internal sealed record NewBranch(Guid BusinessId, string SiteName, string SiteCode, string Address, string Area);

/// <summary>Makes a licence key.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteId">The branch.</param>
/// <param name="IsReplacement">Whether another computer takes the place of the one that sent records.</param>
internal sealed record NewKey(Guid BusinessId, Guid SiteId, bool IsReplacement);

/// <summary>Records what a business paid.</summary>
/// <param name="PaymentId">Made by the page, so that the same payment sent twice counts once.</param>
/// <param name="BusinessId">The business.</param>
/// <param name="Amount">In rupees. It is negative when it corrects an earlier one.</param>
/// <param name="Way">"Bank", "Cash", "Wallet" or "Cheque".</param>
/// <param name="PaidOn">On which day.</param>
/// <param name="PaidUntil">The last day that is paid from now on.</param>
/// <param name="Note">What else should be known.</param>
internal sealed record NewPayment(Guid PaymentId, Guid BusinessId, decimal Amount, string Way, DateOnly PaidOn, DateOnly PaidUntil, string? Note);

/// <summary>Stops or continues the licence of a branch.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteId">The branch.</param>
/// <param name="IsStopped">Whether it stops.</param>
internal sealed record LicenceStop(Guid BusinessId, Guid SiteId, bool IsStopped);
