namespace App.Site.Practice;

/// <summary>The test database of a site.</summary>
/// <param name="State">What it does now.</param>
/// <param name="Address">Where this computer opens it, or null if it is not open.</param>
/// <param name="NetworkAddress">Where other devices open it, or null if they cannot.</param>
public sealed record TestDatabaseInfo(TestDatabaseState State, string? Address, string? NetworkAddress);
