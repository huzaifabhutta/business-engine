namespace App.Cloud.Guests;

/// <summary>What a phone says each time. A stranger can write anything here.</summary>
/// <param name="Code">What was scanned.</param>
/// <param name="Phone">A secret that the phone made itself. Only a hash of it is ever kept.</param>
internal sealed record GuestQuestion(string Code, string Phone);
