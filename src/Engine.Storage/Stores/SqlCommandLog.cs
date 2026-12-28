using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlCommandLog(SqlScope scope) : ICommandLog
{
    public async Task<(string Fingerprint, string ResultJson)?> FindAsync(Guid commandId, CancellationToken cancel)
    {
        var found = await scope.Session.QueryAsync(
            "SELECT fingerprint, result_json FROM commands WHERE command_id = @id",
            r => (r.GetString(0), r.GetString(1)), cancel, ("id", commandId)).ConfigureAwait(false);
        return found.Count == 0 ? null : found[0];
    }

    public Task AddAsync(CommandRecord record, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO commands (command_id, business_id, site_id, device_id, user_id, type, fingerprint, result_json, completed_at)
        VALUES (@id, @business, @site, @device, @user, @type, @fingerprint, @result, @at)
        """,
        cancel, ("id", record.Context.CommandId), ("business", scope.BusinessId), ("site", scope.SiteId), ("device", record.Context.DeviceId),
        ("user", record.Context.UserId), ("type", record.Type), ("fingerprint", record.Fingerprint), ("result", record.ResultJson),
        ("at", SqlText.From(scope.Time.GetUtcNow())));
}
