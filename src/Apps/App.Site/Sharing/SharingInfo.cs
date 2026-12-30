namespace App.Site.Sharing;

/// <summary>Whether tablets and other computers in the building can connect.</summary>
/// <param name="IsOn">Whether they may.</param>
/// <param name="CanChange">False if the program was started with an address for everyone. Then only another start changes it.</param>
/// <param name="Address">What they open. Null while it is off, and also without a network. It leads on to an encrypted address.</param>
/// <param name="Fingerprint">What a tablet shows before it trusts this computer, if it is really connected to this one. Null without an address.</param>
public sealed record SharingInfo(bool IsOn, bool CanChange, string? Address, string? Fingerprint);
