using App.Desk.Parts;
using App.Desk.Words;

namespace App.Desk.Dialogs;

/// <summary>Asks before the main computer stops for everyone.</summary>
/// <param name="words">All words.</param>
/// <param name="end">Ends the app.</param>
/// <param name="hide">Hides the window instead, or null if that is not possible.</param>
internal sealed class LeaveForm(DeskWords words, Action end, Action? hide) : DeskScreen
{
    public override string Title => words["desk.leave"];

    public override IReadOnlyList<Fact> Facts => [new(string.Empty, words["desk.leave-hint"], FactKind.Warning), .. hide is null ? Array.Empty<Fact>() : [new(string.Empty, words["desk.hide-hint"])]];

    public override IReadOnlyList<DeskAction> Actions =>
    [
        .. hide is null ? Array.Empty<DeskAction>() :
        [
            new(words["desk.hide"], DeskKey.F8, () =>
            {
                hide();
                return Task.CompletedTask;
            }) { IsMain = true },
        ],
        new(words["desk.leave"], DeskKey.Enter, () =>
        {
            end();
            return Task.CompletedTask;
        }) { IsDanger = true },
    ];
}
