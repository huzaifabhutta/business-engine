namespace App.Site.Practice;

/// <summary>The test database of a site.</summary>
/// <param name="State">What it does now.</param>
/// <param name="Address">Where this computer opens it, or null if it is not open.</param>
/// <param name="Prints">Whether it uses the printers.</param>
public sealed record TestDatabaseInfo(TestDatabaseState State, string? Address, bool Prints);
