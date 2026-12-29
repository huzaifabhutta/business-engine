using Engine.Contracts.Queries;

namespace App.Site.Printing;

/// <summary>Which printers there are, what they are for, and which of them needs help.</summary>
public sealed record ReadPrinters : IQuery<PrinterList>;
