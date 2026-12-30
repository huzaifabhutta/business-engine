namespace App.Site.Logs;

/// <summary>
/// A fault as support sees it. It names parts of the program, never what a message said, because a message can repeat what somebody typed.
/// </summary>
/// <param name="LastAt">When it happened the last time.</param>
/// <param name="Count">How often it happened.</param>
/// <param name="Level">"Warning", "Error" or "Critical".</param>
/// <param name="Source">The part of the program that noticed it.</param>
/// <param name="Code">The fixed code or the kind of the fault, or empty.</param>
/// <param name="Place">Where in the program it happened, or null.</param>
public sealed record ReportedFault(DateTimeOffset LastAt, int Count, string Level, string Source, string Code, string? Place);
