using Engine.Contracts.Queries;

namespace App.Site.Health;

/// <summary>What a manager wants to know about the main computer.</summary>
public sealed record ReadComputer : IQuery<ComputerInfo>;
