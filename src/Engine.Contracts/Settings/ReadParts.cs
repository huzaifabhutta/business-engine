using Engine.Contracts.Queries;

namespace Engine.Contracts.Settings;

/// <summary>Reads which modules and parts this business uses, and which it could use. Only for owners.</summary>
public sealed record ReadParts : IQuery<IReadOnlyList<PartInfo>>;
