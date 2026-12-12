// Integration check for the Supabase adapter. Uses a scratch database and synthetic IDs only.
// dotnet run --project tests/ThisWeeks20.Storage.Check -- "Host=...;Database=...;Username=...;Password=..."
using Npgsql;
using ThisWeeks20.Outreach;
using ThisWeeks20.Storage;

var cs = args.FirstOrDefault() ?? Environment.GetEnvironmentVariable("ConnectionStrings__Supabase")
    ?? throw new InvalidOperationException("Pass a scratch connection string.");
var migration = await File.ReadAllTextAsync(Path.Combine(FindRoot(), "db/migrations/001_weekly_lists_and_card_status.sql"));
var failures = 0;
void Check(bool ok, string what) { Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {what}"); if (!ok) failures++; }

await using (var setup = new NpgsqlDataSourceBuilder(cs).Build())
{
    await setup.CreateCommand(migration).ExecuteNonQueryAsync();
    await setup.CreateCommand(migration).ExecuteNonQueryAsync();   // must be re-runnable
}
Check(true, "migration runs twice");

var run = Guid.NewGuid().ToString("N")[..8];          // isolate this run's rows
var week = new DateOnly(2026, 12, 7);
ListMember Rec(string id, int rank) => new(id, rank);
var recs = new[] { Rec("C900001", 1), Rec("C900002", 2) };

await using (var db = new NpgsqlDataSourceBuilder(cs).Build())
{
    var lists = new PostgresWeeklyListStore(db);
    var store = new PostgresOutreachStore(db);
    var listA = await lists.SaveListAsync($"hash-{run}-A", week, recs, default);
    Check(listA == await lists.SaveListAsync($"hash-{run}-A", week, recs, default), "repeat import returns the same listId");
    var listB = await lists.SaveListAsync($"hash-{run}-B", week, recs, default);
    Check(listA != listB, "a different import gets its own list");
    Check((await store.ListAsync(listA, default)).Count == 0, "fresh list returns no saved changes");

    var first = await store.SaveAsync(listA, "C900001", new StatusUpdate("Called", "Left voicemail"), default);
    var again = await store.SaveAsync(listA, "C900001", new StatusUpdate("Called", "Left voicemail"), default);
    Check(first.UpdatedAt == again.UpdatedAt, "identical save does not add progress");
    Check((await store.ListAsync(listA, default)).Count == 1, "one current value per card");
    Check((await store.ListAsync(listB, default)).Count == 0, "second list untouched");
    await Expect<KeyNotFoundException>(() => store.SaveAsync(listA, "C999999", new StatusUpdate("Called", null), default), "non-member write rejected");
    var reset = await store.SaveAsync(listA, "C900002", new StatusUpdate("Emailed", "Sent confirmed"), default);
    await store.SaveAsync(listA, "C900002", new StatusUpdate("To do"), default);
    Check(reset.Status == "Emailed" && (await store.ListAsync(listA, default)).All(c => c.ConstituentId != "C900002"), "back to To do clears the card");
    await Expect<ArgumentException>(() => store.SaveAsync(listA, "C900002", new StatusUpdate("Sent", null), default), "invalid status rejected");
}

// New connection pool = backend restart: status must still be there.
await using (var db = new NpgsqlDataSourceBuilder(cs).Build())
{
    var lists = new PostgresWeeklyListStore(db);
    var listA = await lists.SaveListAsync($"hash-{run}-A", week, recs, default);
    var saved = await new PostgresOutreachStore(db).ListAsync(listA, default);
    Check(saved.Count == 1 && saved[0] is { Status: "Called", Outcome: "Left voicemail" }, "status survives a restart");
    Check(saved[0].UpdatedAt.Offset == TimeSpan.Zero, "updatedAt is UTC");
}
Console.WriteLine(failures == 0 ? "All storage checks passed." : $"{failures} check(s) failed.");
return failures == 0 ? 0 : 1;

async Task Expect<T>(Func<Task> act, string what) where T : Exception
{
    try { await act(); Check(false, what); } catch (T) { Check(true, what); }
}
static string FindRoot()
{
    var d = new DirectoryInfo(AppContext.BaseDirectory);
    while (d is not null && !File.Exists(Path.Combine(d.FullName, "ThisWeeks20.sln"))) d = d.Parent;
    return d?.FullName ?? Directory.GetCurrentDirectory();
}
