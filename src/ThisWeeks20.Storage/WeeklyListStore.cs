using Npgsql;
namespace ThisWeeks20.Storage;

public sealed record ListMember(string ConstituentId, int Rank);

/// <summary>Saves the ranked list once per import and week and returns its stable listId.</summary>
public interface IWeeklyListStore
{
    /// <param name="importKey">The importId or the content hash of the four CSVs.</param>
    Task<Guid> SaveListAsync(string importKey, DateOnly weekStart,
        IReadOnlyList<ListMember> members, CancellationToken ct);
}

public sealed class PostgresWeeklyListStore(NpgsqlDataSource db) : IWeeklyListStore
{
    public async Task<Guid> SaveListAsync(string importKey, DateOnly weekStart,
        IReadOnlyList<ListMember> members, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        // Re-importing the same files reuses the list, so saved progress survives.
        await using var get = new NpgsqlCommand("""
            with ins as (
              insert into outreach.weekly_lists (import_key, week_start) values ($1, $2)
              on conflict (import_key, week_start) do nothing returning list_id, true as created)
            select list_id, created from ins
            union all
            select list_id, false from outreach.weekly_lists where import_key = $1 and week_start = $2
            limit 1
            """, conn, tx);
        get.Parameters.AddWithValue(importKey);
        get.Parameters.AddWithValue(weekStart);
        Guid listId; bool created;
        await using (var r = await get.ExecuteReaderAsync(ct))
        {
            await r.ReadAsync(ct);
            listId = r.GetGuid(0); created = r.GetBoolean(1);
        }

        // Membership is fixed once the list exists. Ranking is never edited later.
        if (created)
        {
            var batch = new NpgsqlBatch(conn, tx);
            foreach (var rec in members)
            {
                var c = new NpgsqlBatchCommand(
                    "insert into outreach.weekly_list_members (list_id, constituent_id, rank) values ($1, $2, $3)");
                c.Parameters.AddWithValue(listId);
                c.Parameters.AddWithValue(rec.ConstituentId);
                c.Parameters.AddWithValue(rec.Rank);
                batch.BatchCommands.Add(c);
            }
            if (batch.BatchCommands.Count > 0) await batch.ExecuteNonQueryAsync(ct);
        }
        await tx.CommitAsync(ct);
        return listId;
    }
}
