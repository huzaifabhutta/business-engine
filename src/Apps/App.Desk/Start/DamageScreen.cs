using System.Text.Json;
using System.Text.Json.Nodes;
using App.Desk.Parts;
using App.Desk.Words;
using App.Screens;

namespace App.Desk.Start;

/// <summary>What to do while the records of the main computer are damaged.</summary>
internal static class DamageScreen
{
    private static readonly string[] Steps = ["damage.keep", "damage.paper", "damage.call"];

    public static NoticeScreen Create(Desk desk, JsonObject answer, DeskAction language, Action begin)
    {
        var (words, damage) = (desk.Words, answer.Deserialize<DamageInfo>(JsonSerializerOptions.Web)!);
        var time = damage.NewestBackup is { } made ? DeskWords.DayAndTime(TimeZoneInfo.ConvertTime(made, desk.Time.LocalTimeZone).DateTime) : words["copy.never"];
        List<Fact> facts = [.. Steps.Select((step, i) => new Fact($"{i + 1}.", words[step], FactKind.Warning))];
        facts.AddRange([new(words["damage.backup"], time), new(words["copy"], words[damage.HasOnlineCopy ? "yes" : "no"]), new(words["damage.support"], damage.Details)]);
        if (!desk.IsBesideSite) return new NoticeScreen(words["damage.title"], [.. facts, new(string.Empty, words["damage.restore"])]) { Do = [language] };
        var restore = new DeskAction(words["desk.restore"], DeskKey.Enter, () => desk.GoAsync(new RestoreScreen(desk, begin, () =>
        {
            begin();
            return Task.CompletedTask;
        })
        { IsDamaged = true }))
        { IsMain = true };
        return new NoticeScreen(words["damage.title"], facts) { Do = [restore, language] };
    }
}
