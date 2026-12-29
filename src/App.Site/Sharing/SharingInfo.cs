namespace App.Site.Sharing;

/// <summary>Whether tablets and other computers in the building can connect.</summary>
/// <param name="IsOn">Whether they may.</param>
/// <param name="CanChange">False if the program was started with an address for everyone. Then only another start changes it.</param>
/// <param name="Address">What they open. Null while it is off, and also without a network.</param>
public sealed record SharingInfo(bool IsOn, bool CanChange, string? Address);
