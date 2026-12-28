using Engine.Contracts.Queries;

namespace Modules.Restaurant.Tables;

/// <summary>The areas and tables of this site. Those no longer used are included and marked, so that they can be used again.</summary>
public sealed record ListTables : IQuery<TablePlan>;
