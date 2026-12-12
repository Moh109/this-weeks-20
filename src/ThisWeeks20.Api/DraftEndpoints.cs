using ThisWeeks20.Business;
using ThisWeeks20.Drafting;

namespace ThisWeeks20.Api;

internal static class DraftEndpoints
{
    public static void AddDrafting(this IServiceCollection services)
    {
        // Ali can inject the template into a provider-backed implementation for fallback.
        services.AddSingleton<TemplateEmailDrafter>();
        services.AddScoped<IEmailDrafter>(sp => sp.GetRequiredService<TemplateEmailDrafter>());
    }

    public static void MapDrafting(this WebApplication app)
    {
        app.MapPost("/api/drafts", async (DraftRequest input, IEmailDrafter drafter, CancellationToken ct) =>
        {
            if (!input.IsValid())
                return Results.BadRequest("Choose an eligible reason, supported tone and nonnegative signals.");
            return Results.Ok(await drafter.DraftAsync(input, ct));
        });
    }
}
