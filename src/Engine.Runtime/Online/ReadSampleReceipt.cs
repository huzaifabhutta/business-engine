using Engine.Contracts.Queries;
using Engine.Contracts.Receipts;

namespace Engine.Runtime.Online;

/// <summary>Shows an invented receipt with a closing line that nobody saved yet. At the site, its printer draws the same one.</summary>
/// <param name="ClosingLine">The last line, or null for none.</param>
public sealed record ReadSampleReceipt(string? ClosingLine) : IQuery<Receipt>;
