using Engine.Contracts.Sales;

namespace App.Desk.Restaurant;

/// <summary>A line of an order as the person sees it.</summary>
/// <param name="Content">With all changes.</param>
/// <param name="IsNew">Whether nobody else knows it yet.</param>
/// <param name="IsChanged">Whether a change is not saved yet.</param>
internal sealed record OrderLine(SaleLine Content, bool IsNew, bool IsChanged);
