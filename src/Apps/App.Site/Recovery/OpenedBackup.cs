using Engine.Runtime.Modules;
using Engine.Storage;
using Engine.Storage.Backups;

namespace App.Site.Recovery;

/// <summary>A backup that was decrypted beside the database in use, and is good.</summary>
/// <param name="Database">Its records.</param>
/// <param name="Modules">The modules of the program.</param>
/// <param name="NodeId">The ID that this computer gets in it.</param>
/// <param name="BusinessId">Its business.</param>
/// <param name="SiteId">Its site.</param>
/// <param name="RecordsUntil">The last moment that it holds.</param>
/// <param name="TypedKey">The recovery key, if somebody had to type it.</param>
internal sealed record OpenedBackup(
    SqliteDatabase Database, ModuleHost Modules, Guid NodeId, Guid BusinessId, Guid SiteId, DateTimeOffset RecordsUntil, RecoveryKey? TypedKey);
