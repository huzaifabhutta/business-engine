namespace Engine.Core.Settlements;

/// <summary>Where a statement has what. Columns are counted from 0.</summary>
/// <param name="Separator">What stands between two columns.</param>
/// <param name="DateColumn">When the money arrived.</param>
/// <param name="AmountColumn">What arrived.</param>
/// <param name="ReferenceColumn">The number of the payment. Not every statement has one.</param>
/// <param name="DateOrder">How dates with numbers only are written.</param>
public sealed record StatementLayout(char Separator, int? DateColumn, int? AmountColumn, int? ReferenceColumn, DateOrder DateOrder);
