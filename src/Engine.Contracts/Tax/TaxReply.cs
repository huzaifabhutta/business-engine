namespace Engine.Contracts.Tax;

/// <summary>What came back after sending.</summary>
/// <param name="Result">What it means. <see cref="TaxStatus.Pending"/> only if the authority certainly did not get the request.</param>
/// <param name="Text">The reply as it came, without passwords or keys, or null if there was none.</param>
public sealed record TaxReply(TaxResult Result, string? Text);
