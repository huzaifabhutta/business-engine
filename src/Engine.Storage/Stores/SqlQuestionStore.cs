using System.Text.Json;
using Engine.Contracts.Approvals;
using Engine.Runtime.Approvals;
using Engine.Runtime.Json;
using Engine.Runtime.Orders;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlQuestionStore(SqlScope scope) : IQuestionStore
{
    private const string OfThisSite = "q.business_id = @business AND q.site_id = @site";

    public Task SaveAsync(KeptQuestion question, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO owner_questions (question_id, business_id, site_id, subject_id, is_waiting, ends_at, question_json)
        VALUES (@id, @business, @site, @subject, @waiting, @ends, @json)
        ON CONFLICT (question_id) DO UPDATE SET is_waiting = excluded.is_waiting, question_json = excluded.question_json
        """,
        cancel, WithSite(
            ("id", question.Content.QuestionId), ("subject", question.Content.SubjectId), ("waiting", question.Content.State == OwnerQuestionState.Waiting ? 1L : 0L),
            ("ends", SqlText.From(question.Content.EndsAt)), ("json", JsonSerializer.Serialize(question, EngineJson.Options))));

    public async Task<KeptQuestion?> FindAsync(Guid questionId, CancellationToken cancel) =>
        (await ReadWhereAsync("q.question_id = @id", cancel, ("id", questionId)).ConfigureAwait(false)).SingleOrDefault();

    public async Task<IReadOnlyList<KeptQuestion>> ReadWaitingAsync(CancellationToken cancel) => await ReadWhereAsync("q.is_waiting = 1", cancel).ConfigureAwait(false);

    public async Task<IReadOnlyList<(Guid SiteId, KeptQuestion Question)>> ReadOpenOfAllAsync(DateTimeOffset now, CancellationToken cancel) =>
    [
        .. (await scope.Session.QueryAsync(
            """
            SELECT q.site_id, q.question_json, o.order_json FROM owner_questions q
            LEFT JOIN orders o ON o.order_id = q.subject_id AND o.business_id = q.business_id AND o.site_id = q.site_id
            WHERE q.business_id = @business AND q.is_waiting = 1 AND q.ends_at > @now
              AND NOT EXISTS (SELECT 1 FROM owner_answers a WHERE a.question_id = q.question_id AND a.business_id = q.business_id)
              AND NOT EXISTS (SELECT 1 FROM documents d WHERE d.document_id = q.subject_id AND d.business_id = q.business_id)
            ORDER BY q.ends_at, q.question_id
            """,
            r => (Site: r.GetGuid(0), Question: Read<KeptQuestion>(r.GetString(1)), Order: r.GetStringOrNull(2) is { } order ? Read<Order>(order) : null),
            cancel, ("business", scope.BusinessId), ("now", SqlText.From(now))).ConfigureAwait(false))
            .Where(q => q.Question.IsAbout(q.Order)).Select(q => (q.Site, q.Question)),
    ];

    public async Task<bool> AnswerAsync(OwnerAnswer answer, DateTimeOffset at, CancellationToken cancel) => await scope.Session.ExecuteAsync(
        """
        INSERT INTO owner_answers (question_id, business_id, site_id, state, user_id, user_name, answered_at)
        VALUES (@id, @business, @site, @state, @user, @name, @at) ON CONFLICT (question_id) DO NOTHING
        """,
        cancel, WithSite(("id", answer.QuestionId), ("state", $"{answer.State}"), ("user", answer.UserId), ("name", answer.Name), ("at", SqlText.From(at)))).ConfigureAwait(false) == 1;

    public async Task<IReadOnlyList<OwnerAnswer>> ReadAnswersAsync(CancellationToken cancel) => await scope.Session.QueryAsync(
        $"""
        SELECT a.question_id, a.state, a.user_id, a.user_name FROM owner_questions q
        JOIN owner_answers a ON a.question_id = q.question_id AND a.business_id = q.business_id AND a.site_id = q.site_id
        WHERE {OfThisSite} AND q.is_waiting = 1 ORDER BY a.answered_at, a.question_id
        """,
        r => new OwnerAnswer(r.GetGuid(0), Enum.Parse<OwnerQuestionState>(r.GetString(1)), r.GetGuid(2), r.GetString(3)), cancel, WithSite()).ConfigureAwait(false);

    private Task<List<KeptQuestion>> ReadWhereAsync(string condition, CancellationToken cancel, params (string, object?)[] values) => scope.Session.QueryAsync(
        $"SELECT q.question_json FROM owner_questions q WHERE {OfThisSite} AND {condition} ORDER BY q.ends_at, q.question_id",
        r => Read<KeptQuestion>(r.GetString(0)), cancel, WithSite(values));

    private static T Read<T>(string json) => JsonSerializer.Deserialize<T>(json, EngineJson.Options)!;

    private (string, object?)[] WithSite(params (string, object?)[] values) => [("business", scope.BusinessId), ("site", scope.SiteId), .. values];
}
