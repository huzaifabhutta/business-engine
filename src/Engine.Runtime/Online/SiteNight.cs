namespace Engine.Runtime.Online;

/// <summary>One business day at one site. All amounts come from the same reports that the site itself shows.</summary>
/// <param name="SiteId">The site.</param>
/// <param name="Name">Its name.</param>
/// <param name="State">Whether the figures are final, and if not, why.</param>
/// <param name="LastHeardAt">When the site last reached the cloud.</param>
/// <param name="Bills">How many sales there were.</param>
/// <param name="Sales">What was sold, with tax.</param>
/// <param name="Returns">What was given back, below zero.</param>
/// <param name="Discount">The discounts in it.</param>
/// <param name="Tax">The tax in it.</param>
/// <param name="Total">Sales and returns together.</param>
/// <param name="Payments">How it was paid.</param>
/// <param name="PaidOut">Cash that was taken out for expenses.</param>
/// <param name="Expected">The cash that should be there, or null when nobody had any.</param>
/// <param name="Counted">The cash that was counted, or null before the closing.</param>
/// <param name="Difference">Below zero when cash is missing, or null before the closing.</param>
/// <param name="Exceptions">What an owner should notice.</param>
/// <param name="LastSunday">The end of the last whole week that is over there, whatever day the figures are about.</param>
public sealed record SiteNight(
    Guid SiteId, string Name, NightState State, DateTimeOffset? LastHeardAt, int Bills, decimal Sales, decimal Returns, decimal Discount,
    decimal Tax, decimal Total, IReadOnlyList<NightPayment> Payments, decimal PaidOut, decimal? Expected, decimal? Counted, decimal? Difference,
    IReadOnlyList<NightNotice> Exceptions, DateOnly LastSunday)
{
    /// <summary>Only then the figures cannot change any more.</summary>
    public bool IsComplete => State == NightState.Complete;
}
