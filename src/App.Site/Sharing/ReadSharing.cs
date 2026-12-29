using Engine.Contracts.Queries;

namespace App.Site.Sharing;

/// <summary>Whether other devices can connect, and at which address.</summary>
public sealed record ReadSharing : IQuery<SharingInfo>;
