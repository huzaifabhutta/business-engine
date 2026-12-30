using Engine.Contracts.Commands;

namespace App.Site.Backups;

/// <summary>Makes a backup now, for example before work on the computer. It follows in the background, because a large database takes a while.</summary>
public sealed record MakeBackup : ICommand<bool>;
