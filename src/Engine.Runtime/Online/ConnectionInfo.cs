namespace Engine.Runtime.Online;

/// <summary>How far the computer of a site is.</summary>
/// <param name="IsConnected">Whether a computer has used a code or a key.</param>
/// <param name="HasRecords">Whether it already sent something. Then only support can connect another one.</param>
/// <param name="CodeEndsAt">Until when an unused code works, or null.</param>
public sealed record ConnectionInfo(bool IsConnected, bool HasRecords, DateTimeOffset? CodeEndsAt);
