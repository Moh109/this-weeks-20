using Npgsql;
using ThisWeeks20.Outreach;

namespace ThisWeeks20.Storage;

/// <summary>Card status in Supabase/Postgres. One current value per (list, donor).</summary>
public sealed class PostgresOutreachStore(NpgsqlDataSource db) : IOutreachStore
{
    public static readonly IReadOnlySet<string> Statuses =
        new HashSet<string>(StringComparer.Ordinal) { "To do", "Called", "Emailed", "Deferred" };

    public async Task<IReadOnlyList<CardStatus>> ListAsync(Guid listId, CancellationToken ct)
    {
        await using var cmd = db.CreateCommand("""
            select constituent_id, status, outcome, updated_at
            from outreach.card_status where list_id = $1 order by updated_at, constituent_id
            """);
        cmd.Parameters.AddWithValue(listId);
        var result = new List<CardStatus>();
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct)) result.Add(Read(r));
        return result;
    }

    public async Task<CardStatus> SaveAsync(Guid listId, string constituentId, StatusUpdate update, CancellationToken ct)
    {
        if (!Statuses.Contains(update.Status))
            throw new ArgumentException($"Status must be one of: {string.Join(", ", Statuses)}.", nameof(update));
        var outcome = string.IsNullOrWhiteSpace(update.Outcome) ? null : update.Outcome.Trim();
        if (outcome is { Length: > 200 }) throw new ArgumentException("Outcome must be 200 characters or fewer.", nameof(update));

        if (update.Status == "To do")
        {
            // Matches the in-memory store: back to "To do" clears the saved change.
            await using var del = db.CreateCommand("""
                with gone as (delete from outreach.card_status where list_id = $1 and constituent_id = $2 returning 1)
                select exists (select 1 from outreach.weekly_list_members where list_id = $1 and constituent_id = $2)
                """);
            del.Parameters.AddWithValue(listId);
            del.Parameters.AddWithValue(constituentId);
            if (!(bool)(await del.ExecuteScalarAsync(ct))!)
                throw new KeyNotFoundException($"{constituentId} is not on list {listId}.");
            return new CardStatus(constituentId, "To do", null, DateTimeOffset.UtcNow);
        }

        // Identical saves hit the WHERE clause, write nothing and keep updated_at.
        await using var cmd = db.CreateCommand("""
            with up as (
              insert into outreach.card_status (list_id, constituent_id, status, outcome)
              values ($1, $2, $3, $4)
              on conflict (list_id, constituent_id) do update
                set status = excluded.status, outcome = excluded.outcome, updated_at = now()
                where outreach.card_status.status  is distinct from excluded.status
                   or outreach.card_status.outcome is distinct from excluded.outcome
              returning constituent_id, status, outcome, updated_at)
            select * from up
            union all
            select constituent_id, status, outcome, updated_at from outreach.card_status
            where list_id = $1 and constituent_id = $2 and not exists (select 1 from up)
            """);
        cmd.Parameters.AddWithValue(listId);
        cmd.Parameters.AddWithValue(constituentId);
        cmd.Parameters.AddWithValue(update.Status);
        cmd.Parameters.AddWithValue((object?)outcome ?? DBNull.Value);
        try
        {
            await using var r = await cmd.ExecuteReaderAsync(ct);
            await r.ReadAsync(ct);
            return Read(r);
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            // The FK on weekly_list_members is the membership check.
            throw new KeyNotFoundException($"{constituentId} is not on list {listId}.");
        }
    }

    private static CardStatus Read(NpgsqlDataReader r) => new(
        r.GetString(0), r.GetString(1), r.IsDBNull(2) ? null : r.GetString(2),
        new DateTimeOffset(DateTime.SpecifyKind(r.GetDateTime(3), DateTimeKind.Utc)));
}
