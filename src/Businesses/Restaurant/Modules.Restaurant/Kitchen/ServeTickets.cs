using Engine.Contracts.Commands;

namespace Modules.Restaurant.Kitchen;

/// <summary>Says that guests got what is on finished tickets, or that they did not get it after all. Returns how many tickets that are.</summary>
/// <param name="Numbers">The numbers of the tickets.</param>
/// <param name="IsServed">False when somebody pressed it by mistake.</param>
public sealed record ServeTickets(IReadOnlyList<long> Numbers, bool IsServed) : ICommand<int>;
