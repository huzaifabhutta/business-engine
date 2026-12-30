using Engine.Contracts.Queries;

namespace App.Site.Practice;

/// <summary>Whether the test database is open, and at which address.</summary>
public sealed record ReadTestDatabase : IQuery<TestDatabaseInfo>;
