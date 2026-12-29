using Engine.Contracts.Commands;
using Engine.Contracts.Tax;

namespace Engine.Runtime.Taxes;

/// <summary>
/// Saves the answer of the authority, or why there is none. Only the program itself uses it. The result tells whether something
/// was saved: a document that already has an answer keeps it.
/// </summary>
/// <param name="DocumentId">The sale or credit note.</param>
/// <param name="Result">Where the document stands now.</param>
/// <param name="Reply">What came back, or null.</param>
public sealed record RecordTaxResult(Guid DocumentId, TaxResult Result, string? Reply) : ICommand<bool>;
