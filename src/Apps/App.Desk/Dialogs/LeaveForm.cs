using App.Desk.Parts;
using App.Desk.Words;

namespace App.Desk.Dialogs;

/// <summary>Asks before the main computer stops for everyone.</summary>
/// <param name="words">All words.</param>
/// <param name="end">Ends the app.</param>
internal sealed class LeaveForm(DeskWords words, Action end) : DeskScreen
{
    public override string Title => words["desk.leave"];

    public override IReadOnlyList<Fact> Facts => [new(string.Empty, words["desk.leave-hint"], FactKind.Warning)];

    public override IReadOnlyList<DeskAction> Actions =>
    [
        new(words["desk.leave"], DeskKey.Enter, () =>
        {
            end();
            return Task.CompletedTask;
        }) { IsDanger = true },
    ];
}
