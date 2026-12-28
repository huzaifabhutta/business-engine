using Engine.Contracts.Commands;

namespace Engine.Runtime.Online;

/// <summary>An owner lets support look at the business for 24 hours. An earlier permission ends.</summary>
public sealed record AllowSupport : ICommand<SupportCode>;
