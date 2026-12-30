using Engine.Runtime.Catalog;

namespace App.Cloud.Guests;

/// <summary>What a guest can choose from.</summary>
/// <param name="Business">The name of the business.</param>
/// <param name="Spot">Where the guest is.</param>
/// <param name="Language">The language of the business.</param>
/// <param name="Kind">The kind of business whose words the page uses, or null for the usual ones.</param>
/// <param name="Catalog">Everything that is offered.</param>
internal sealed record GuestCatalog(string Business, string Spot, string Language, string? Kind, CatalogContent Catalog);
