using System.Text.RegularExpressions;
using ThisWeeks20.Storage;

namespace ThisWeeks20.Api;

// Owner: Mohamed. Saves the weekly list and returns its stable listId.
internal static partial class ListEndpoints
{
    public sealed record SaveListRequest(string ImportKey, DateOnly WeekStart, IReadOnlyList<ListMember> Members);

    [GeneratedRegex("^[A-Za-z0-9_-]{1,32}$")] private static partial Regex IdPattern();
    [GeneratedRegex("^[A-Za-z0-9:_-]{1,128}$")] private static partial Regex KeyPattern();

    public static void MapLists(this WebApplication app)
    {
        // Same importKey + week returns the same listId, so progress survives re-imports and restarts.
        app.MapPost("/api/lists", async (SaveListRequest req, IWeeklyListStore lists, CancellationToken ct) =>
        {
            if (req.ImportKey is null || !KeyPattern().IsMatch(req.ImportKey) || req.WeekStart == default ||
                req.Members is null || req.Members.Count is < 1 or > 25 ||
                req.Members.Any(m => m is null || m.ConstituentId is null || !IdPattern().IsMatch(m.ConstituentId) || m.Rank < 1) ||
                req.Members.Select(m => m.ConstituentId).Distinct(StringComparer.OrdinalIgnoreCase).Count() != req.Members.Count ||
                req.Members.Select(m => m.Rank).Distinct().Count() != req.Members.Count)
                return Results.BadRequest("Supply importKey, weekStart and 1–25 members with unique IDs and ranks.");
            return Results.Ok(new { listId = await lists.SaveListAsync(req.ImportKey, req.WeekStart, req.Members, ct) });
        });
    }

    /// <summary>Turns store errors into 404/400 instead of 500 for every /api route.</summary>
    public static void UseStorageErrors(this WebApplication app) => app.Use(async (ctx, next) =>
    {
        try { await next(ctx); }
        catch (KeyNotFoundException) when (!ctx.Response.HasStarted)
        { ctx.Response.StatusCode = 404; await ctx.Response.WriteAsync("Not on this list."); }
        catch (ArgumentException e) when (!ctx.Response.HasStarted)
        { ctx.Response.StatusCode = 400; await ctx.Response.WriteAsync(e.Message); }
    });
}
