namespace App.Cloud.Guests;

/// <summary>A guest wants somebody to come.</summary>
/// <param name="Code">What was scanned.</param>
/// <param name="Phone">The secret of the phone.</param>
/// <param name="Topic">What for.</param>
internal sealed record GuestCall(string Code, string Phone, string Topic);
