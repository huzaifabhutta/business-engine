using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Items.Presentation;

/// <summary>Carries out <see cref="DescribeItem"/>.</summary>
public sealed class DescribeItemHandler : CommandHandler<DescribeItem, ItemDescription>
{
    /// <summary>A few lines on a phone.</summary>
    private const int LongestText = 300;

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    public override bool ChangesSettings => true;

    /// <inheritdoc/>
    protected override async Task<ItemDescription> HandleAsync(
        DescribeItem command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var text = string.IsNullOrWhiteSpace(command.Text) ? null : command.Text.Trim();
        if (text?.Length > LongestText) throw new RefusedException("item.description-long", $"A description has at most {LongestText} characters.");

        var before = await DescriptionReader.RequireAsync(command.ItemId, transaction, cancel).ConfigureAwait(false);
        var after = before with { Text = text };
        await transaction.Items.DescribeAsync(command.ItemId, text, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("item.described", moment, after, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "item.described", command.ItemId, new { before = before.Text, after = text }, cancel).ConfigureAwait(false);
        return after;
    }
}
