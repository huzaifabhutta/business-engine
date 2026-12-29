namespace App.Screens;

/// <summary>What a tablet needs before it can connect with encryption.</summary>
/// <param name="Address">Where everything is, once the tablet trusts the certificate.</param>
/// <param name="Fingerprint">People compare it with the one that the main computer shows.</param>
public sealed record OfferInfo(string Address, string Fingerprint);
