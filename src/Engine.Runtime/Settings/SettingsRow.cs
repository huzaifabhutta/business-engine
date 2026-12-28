namespace Engine.Runtime.Settings;

/// <summary>One row of settings, as the cloud has it.</summary>
/// <param name="Table">The table.</param>
/// <param name="IsRemoved">Whether the row was removed.</param>
/// <param name="RowJson">The whole row, or the row as it was before it was removed.</param>
public sealed record SettingsRow(string Table, bool IsRemoved, string RowJson);
