namespace Engine.Contracts.Tax;

/// <summary>A kind of tax, and the authority's code for the items that have it.</summary>
/// <param name="Category">The name of the kind, as in the tax rates.</param>
/// <param name="ItemCount">How many items in use have it.</param>
/// <param name="Classification">The code, or null if none was entered.</param>
public sealed record TaxCategoryCode(string Category, int ItemCount, string? Classification);
