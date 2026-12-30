using Engine.Contracts.Queries;

namespace App.Site.Health;

/// <summary>Collects what support needs to find a fault. Never sales, customers, names of employees, PINs or keys.</summary>
public sealed record ReadSupportReport : IQuery<SupportReport>;
