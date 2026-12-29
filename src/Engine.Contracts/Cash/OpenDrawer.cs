using Engine.Contracts.Commands;

namespace Engine.Contracts.Cash;

/// <summary>
/// Records that someone opens the cash drawer of this station without a sale. The owner sees it among the exceptions. The app opens the
/// drawer after this was saved, so that it is never open without a record. Returns the business day it counts towards.
/// </summary>
/// <param name="Reason">Why, such as "Change for a customer".</param>
public sealed record OpenDrawer(string Reason) : ICommand<DateOnly>;
