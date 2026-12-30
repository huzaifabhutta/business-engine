using Engine.Contracts.Commands;

namespace Engine.Contracts.Settings;

/// <summary>
/// Sets tax rates that apply from a day on. Earlier bills, and returns of them, keep their own rate. A rate for the same day is replaced.
/// Returns the version of the settings.
/// </summary>
/// <param name="StartsOn">The first business day. Not before today, because those bills were made.</param>
/// <param name="Rates">The new rates. All others stay as they are.</param>
/// <param name="IsConfirmed">Whether the sender checked that they are right. Real sales need that.</param>
public sealed record ChangeTaxRates(DateOnly StartsOn, IReadOnlyList<NewTaxRate> Rates, bool IsConfirmed) : ICommand<int>;
