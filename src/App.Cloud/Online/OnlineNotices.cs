using Engine.Contracts.Notices;
using Microsoft.Extensions.Logging;

namespace App.Cloud.Online;

/// <summary>Writes the engine's warnings to the log. They come from sales, which the cloud does not make, but none may get lost.</summary>
internal sealed partial class OnlineNotices(ILogger log) : INoticeReceiver
{
    public void Receive(EngineNotice notice) => LogNotice(log, notice.Code);

    [LoggerMessage(LogLevel.Warning, "The engine warns: {Code}")]
    private static partial void LogNotice(ILogger log, string code);
}
