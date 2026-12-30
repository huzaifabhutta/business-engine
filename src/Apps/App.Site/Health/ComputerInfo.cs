namespace App.Site.Health;

/// <summary>The answer to <see cref="ReadComputer"/>.</summary>
/// <param name="Version">The version of the program that runs there.</param>
/// <param name="LastBackup">When the newest backup was made, or null if there is none yet.</param>
public sealed record ComputerInfo(string Version, DateTimeOffset? LastBackup);
