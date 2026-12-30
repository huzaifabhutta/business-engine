namespace App.Desk;

/// <summary>The places of the app that a kind of business fills. Without one, they stay empty.</summary>
internal interface IDeskPlaces
{
    /// <summary>Its pages, the first one being where people begin.</summary>
    IReadOnlyList<DeskPage> Pages { get; }

    /// <summary>Reports that say nothing in this business.</summary>
    IReadOnlyList<string> HiddenReports { get; }

    /// <summary>Reads again what its pages share.</summary>
    /// <param name="type">What happened, or null for anything.</param>
    Task RefreshAsync(string? type);

    /// <summary>What the staff call the place that an order belongs to, or null if it has none.</summary>
    /// <param name="attributes">The attributes of the order.</param>
    string? PlaceOf(IReadOnlyDictionary<string, string>? attributes);

    /// <summary>Goes to where the money for an order is taken.</summary>
    /// <param name="orderId">The order.</param>
    Task PayAsync(Guid orderId);
}
