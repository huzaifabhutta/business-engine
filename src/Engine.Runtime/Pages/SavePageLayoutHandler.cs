using System.Text.RegularExpressions;
using Engine.Contracts.Pages;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Pages;

/// <summary>Handles <see cref="SavePageLayout"/>. The figures in a block are asked for by the page, with the permissions of the person.</summary>
public sealed partial class SavePageLayoutHandler : CommandHandler<SavePageLayout, bool>
{
    private const int MostBlocks = 40;

    private static readonly int[] Widths = [2, 3, 4, 6];

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ViewReports;

    /// <inheritdoc/>
    public override bool HasEvent => false;

    /// <inheritdoc/>
    protected override async Task<bool> HandleAsync(SavePageLayout command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (!BlockName().IsMatch(command.Page) || (command.Blocks is { } blocks && !IsPossible(blocks)))
            throw new RefusedException("page.layout-invalid", "A page has at most 40 different blocks, each 2, 3, 4 or 6 sixths wide.");

        await transaction.Pages.SaveAsync(moment.Operator.UserId, command.Page, command.Blocks, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "page.arranged", moment.Operator.UserId, new { command.Page, IsOriginal = command.Blocks is null }, cancel).ConfigureAwait(false);
        return true;
    }

    private static bool IsPossible(IReadOnlyList<PageBlock> blocks) =>
        blocks.Count is > 0 and <= MostBlocks && blocks.All(b => b is not null && BlockName().IsMatch(b.Name) && Widths.Contains(b.Width)) && blocks.DistinctBy(b => b.Name).Count() == blocks.Count;

    [GeneratedRegex(@"\A[a-z][a-z0-9.-]{0,39}\z")]
    private static partial Regex BlockName();
}
