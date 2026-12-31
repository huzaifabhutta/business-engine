using Engine.Contracts.Queries;
using Engine.Contracts.Receipts;

namespace Engine.Contracts.Settings;

/// <summary>What the business adds to its receipts, for whoever shows or prints one.</summary>
public sealed record ReadReceiptDesign : IQuery<ReceiptDesign>;
