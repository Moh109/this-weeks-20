using ThisWeeks20.Business;
using ThisWeeks20.Outreach;

namespace ThisWeeks20.Api;

internal static class OutreachEndpoints
{
    public static void AddOutreach(this IServiceCollection services) =>
        services.AddSingleton<IOutreachStore, InMemoryOutreachStore>();

    public static void MapOutreach(this WebApplication app)
    {
        var lists = app.MapGroup("/api/lists/{listId:guid}");
        lists.MapGet("/statuses", async (Guid listId, IOutreachStore store, CancellationToken ct) =>
            Results.Ok(await store.ListAsync(listId, ct)));

        lists.MapPatch("/recommendations/{constituentId}", async (
            Guid listId, string constituentId, StatusUpdate update, IOutreachStore store, CancellationToken ct) =>
        {
            if (listId == Guid.Empty || constituentId.Length > 64 ||
                !constituentId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
                return Results.BadRequest("Invalid list or constituent ID.");

            // Only known outcomes are accepted. Drafts and free-form notes stay in the browser.
            var valid = update.Status switch
            {
                "Emailed" => update.Outcome is null or "Sent confirmed",
                "Deferred" => update.Outcome is null or "Next week",
                "To do" => update.Outcome is null,
                "Called" => update.Outcome is null or "Card updated" or "Will update online"
                    or "Left voicemail" or "No answer" or "Will give this month" or "Gave on the call"
                    or "Not this year" or "Welcomed" or "Wants a tour" or "Tour booked" or "Will think about it",
                _ => false
            };
            if (!valid) return Results.BadRequest("Choose a valid status and matching outcome.");
            return Results.Ok(await store.SaveAsync(listId, constituentId, update, ct));
        });
    }
}
