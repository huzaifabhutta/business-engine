namespace App.Desk.Parts;

/// <summary>Words in a drawing.</summary>
/// <param name="Text">The words.</param>
/// <param name="X">Their middle.</param>
/// <param name="Y">Their middle.</param>
/// <param name="IsUpright">Whether they read from below to above.</param>
public sealed record PlanLabel(string Text, double X, double Y, bool IsUpright);
