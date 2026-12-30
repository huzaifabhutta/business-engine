namespace App.Site.Practice;

/// <summary>What the test database does now.</summary>
public enum TestDatabaseState
{
    /// <summary>The site is not live yet, so its only database is the one for testing.</summary>
    Only,

    /// <summary>It is closed.</summary>
    Closed,

    /// <summary>It is being opened, closed or made again.</summary>
    Changing,

    /// <summary>People can work with it.</summary>
    Open,

    /// <summary>It should be open and cannot be. It is tried again after a while.</summary>
    Failed,
}
