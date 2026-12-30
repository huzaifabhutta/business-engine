using Engine.Contracts.Notices;
using Microsoft.Extensions.Logging;

namespace App.Site.Logs;

/// <summary>Writes the engine's warnings to the log.</summary>
/// <param name="log">The log, or null while nothing runs.</param>
internal sealed partial class LoggedNotices(ILogger? log) : INoticeReceiver
{
    public void Receive(EngineNotice notice)
    {
        if (log is not null) LogNotice(log, notice.Code);
    }

    [LoggerMessage(LogLevel.Warning, "The engine warns: {Code}")]
    private static partial void LogNotice(ILogger log, string code);
}
