using Engine.Contracts.Commands;

namespace App.Site.Printing;

/// <summary>Prints a page to see whether a printer works. Jobs that were given up at it are tried again as well.</summary>
/// <param name="Printer">The name of the printer.</param>
public sealed record PrintTestPage(string Printer) : ICommand<bool>;
