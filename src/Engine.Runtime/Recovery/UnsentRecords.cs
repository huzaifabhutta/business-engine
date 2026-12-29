namespace Engine.Runtime.Recovery;

/// <summary>What a computer recorded and never sent to the cloud.</summary>
/// <param name="Nodes">The computers that this one knew, with itself. What others wrote is newer.</param>
/// <param name="Tables">The rows as they were at the end, table by table: what others refer to comes first.</param>
/// <param name="SettingsCount">How many rows with settings were changed and are not among them, because those of the new computer count.</param>
public sealed record UnsentRecords(IReadOnlyList<Guid> Nodes, IReadOnlyList<UnsentTable> Tables, int SettingsCount);

/// <summary>The unsent rows of one table.</summary>
/// <param name="Name">The table.</param>
/// <param name="Rows">Each row as JSON.</param>
public sealed record UnsentTable(string Name, IReadOnlyList<string> Rows);
