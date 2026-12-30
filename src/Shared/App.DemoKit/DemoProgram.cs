using Engine.Contracts.Commands;
using Engine.Contracts.Queries;

namespace App.DemoKit;

/// <summary>What an invented business needs of the program that runs it.</summary>
/// <param name="Engine">Does what the staff do.</param>
/// <param name="Queries">Answers what they ask.</param>
public sealed record DemoProgram(IEngine Engine, IEngineQueries Queries);
