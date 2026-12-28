namespace App.Web.Answers;

/// <summary>A result, or its first part.</summary>
/// <param name="Result">The result.</param>
/// <param name="Next">Asks for the next part, or null if this is everything.</param>
internal sealed record Answer(object Result, string? Next);
