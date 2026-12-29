namespace App.Cloud.Guests;

/// <summary>A guest does not want an order any more that nobody has accepted yet.</summary>
/// <param name="Code">What was scanned.</param>
/// <param name="Phone">The secret of the phone.</param>
/// <param name="OrderId">The order.</param>
internal sealed record GuestWithdrawal(string Code, string Phone, Guid OrderId);
