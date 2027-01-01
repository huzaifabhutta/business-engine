using App.Desk.Connection;
using App.Desk.Parts;
using App.Desk.Words;
using Engine.Contracts.Security;

namespace App.Desk.Start;

/// <summary>Shows the owner what opens the backups on another computer.</summary>
internal static class RecoveryKeyPage
{
    /// <summary>Shows it once after the set-up. If it cannot be read, the work goes on, because the control panel shows it too.</summary>
    /// <param name="desk">The app.</param>
    /// <param name="pin">The PIN that the owner just chose.</param>
    /// <param name="goOn">What comes after it.</param>
    public static async Task ShowAsync(Desk desk, SecretText pin, Action goOn)
    {
        string key;
        try
        {
            key = await desk.Client.ReadRecoveryKeyAsync(pin, desk.Session).ConfigureAwait(true);
        }
        catch (Exception problem) when (problem is SiteRefusedException or NoConnectionException)
        {
            goOn();
            return;
        }

        var done = new DeskAction(desk.Words["desk.key.done"], DeskKey.Enter, () =>
        {
            goOn();
            return Task.CompletedTask;
        })
        { IsMain = true };
        await desk.GoAsync(new NoticeScreen(desk.Words["desk.key"], Describe(desk.Words, key)) { Do = [done] }).ConfigureAwait(true);
    }

    /// <summary>The key, and what to do with it.</summary>
    /// <param name="words">The words of the person.</param>
    /// <param name="key">The key.</param>
    public static IReadOnlyList<Fact> Describe(DeskWords words, string key) =>
    [
        new(string.Empty, words["desk.key.explain"]),

        // Between Urdu words, its groups still read from left to right.
        new(string.Empty, words.IsRightToLeft ? $"\u2066{key}\u2069" : key, FactKind.Large),
    ];
}
