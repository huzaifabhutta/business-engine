using Engine.Contracts.Queries;

namespace App.Site.Printing;

/// <summary>The printers that the main computer knows by a name, such as one that is connected by USB. None if it runs without the Windows app.</summary>
public sealed record ListLocalPrinters : IQuery<IReadOnlyList<string>>;
