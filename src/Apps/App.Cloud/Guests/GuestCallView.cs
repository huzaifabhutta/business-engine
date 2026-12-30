namespace App.Cloud.Guests;

/// <summary>A call from this spot.</summary>
/// <param name="Topic">What for.</param>
/// <param name="CalledAt">When.</param>
/// <param name="IsAnswered">Whether somebody of the staff said that they take care of it.</param>
internal sealed record GuestCallView(string Topic, DateTimeOffset CalledAt, bool IsAnswered);
