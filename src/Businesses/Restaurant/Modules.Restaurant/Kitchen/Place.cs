namespace Modules.Restaurant.Kitchen;

/// <summary>Where food or drinks are made, such as a kitchen, a tandoor or a bar. It belongs to one site.</summary>
/// <param name="PlaceId">Its ID.</param>
/// <param name="Name">Its name. A printer is linked to it.</param>
/// <param name="Position">Places are shown in this order.</param>
/// <param name="HasScreen">Tickets are shown there on a screen.</param>
/// <param name="HasPrinter">Tickets are printed there.</param>
/// <param name="IsActive">False when it is no longer used.</param>
/// <param name="GroupIds">The parts of the menu that are made there. Each part is made in one place at most.</param>
public sealed record Place(
    Guid PlaceId, string Name, int Position, bool HasScreen, bool HasPrinter, bool IsActive, IReadOnlyList<Guid> GroupIds);
