using Engine.Contracts.Queries;

namespace App.Site.Printing;

/// <summary>Looks for printers at the main computer and in the networks of the building. It takes a few seconds. Those that are connected already are left out.</summary>
public sealed record FindPrinters : IQuery<IReadOnlyList<FoundPrinter>>;
