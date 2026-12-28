using Engine.Contracts.Notices;

namespace Engine.Storage.Tests.Documents;

internal sealed class NoticeList : INoticeReceiver
{
    public List<EngineNotice> Received { get; } = [];

    public void Receive(EngineNotice notice) => Received.Add(notice);
}
