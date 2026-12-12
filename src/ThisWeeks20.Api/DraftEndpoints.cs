using ThisWeeks20.Business;
using ThisWeeks20.Drafting;

namespace ThisWeeks20.Api;

// Uses Claude when Anthropic:ApiKey is set (user secrets locally, Anthropic__ApiKey on Vercel).
// Otherwise, or if Claude fails or its draft breaks a rule, the offline TemplateEmailDrafter answers.
// Paid generation also needs access controls, so outside Development it stays off until
// Drafting:EnableClaude (Drafting__EnableClaude) is true. The endpoint has no sign-in of its own.
internal static class DraftEndpoints
{
    public static bool AddDrafting(this IServiceCollection services, IConfiguration config, IHostEnvironment env)
    {
        services.AddSingleton<TemplateEmailDrafter>();
        var apiKey = config["Anthropic:ApiKey"];
        var allowed = config.GetValue<bool?>("Drafting:EnableClaude") ?? env.IsDevelopment();
        if (string.IsNullOrWhiteSpace(apiKey) || !allowed)
        {
            services.AddSingleton<IEmailDrafter>(sp => sp.GetRequiredService<TemplateEmailDrafter>());
            return false;
        }
        var model = new AnthropicDraftModel(apiKey, config["Anthropic:Model"]);
        var timeout = TimeSpan.FromSeconds(double.TryParse(config["Anthropic:TimeoutSeconds"], out var s) ? s : 30);
        services.AddSingleton<IEmailDrafter>(sp => new ClaudeEmailDrafter(
            model, sp.GetRequiredService<TemplateEmailDrafter>(), timeout,
            sp.GetRequiredService<ILogger<ClaudeEmailDrafter>>()));
        return true;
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
