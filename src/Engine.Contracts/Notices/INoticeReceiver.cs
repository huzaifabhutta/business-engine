namespace Engine.Contracts.Notices;

/// <summary>Shows notices to the operator. The app decides how.</summary>
public interface INoticeReceiver
{
    /// <summary>Called when something should be shown. Must return at once.</summary>
    /// <param name="notice">What to show.</param>
    void Receive(EngineNotice notice);
}
