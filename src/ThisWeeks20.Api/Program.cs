using ThisWeeks20.Storage;
using ThisWeeks20.Api;
using System.Text.Json.Serialization;
using ThisWeeks20.Business;
using ThisWeeks20.Ranking;

var builder = WebApplication.CreateBuilder(args);
var jevEnabled = builder.Services.AddRanking(builder.Configuration); // Jev when Jev:ApiKey is set, else offline
// Reject unexpected fields such as display_name and zip.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow);

var claudeEnabled = builder.Services.AddDrafting(builder.Configuration, builder.Environment); // Claude when Anthropic:ApiKey is set, else templates
builder.Services.AddOutreach();
builder.Services.AddSupabaseStorage(builder.Configuration); // replaces in-memory when ConnectionStrings:Supabase is set
var app = builder.Build();
app.MapDrafting();
app.UseStorageErrors();
app.MapOutreach();
app.MapLists();
var home = Path.Combine(AppContext.BaseDirectory, "app", "index.html");
if (!File.Exists(home))
    throw new FileNotFoundException("Rebuild the API to copy app/index.html.", home);

app.MapGet("/", () => Results.File(home, "text/html; charset=utf-8"));
app.MapGet("/index.html", () => Results.File(home, "text/html; charset=utf-8"));
app.MapGet("/outreach-api.js", () => Results.File(
    Path.Combine(AppContext.BaseDirectory, "app", "outreach-api.js"), "text/javascript; charset=utf-8"));
app.MapGet("/mcfb-logo.png", () => Results.File(
    Path.Combine(AppContext.BaseDirectory, "app", "mcfb-logo.png"), "image/png"));
app.MapGet("/card-draft.js", () => Results.File(
    Path.Combine(AppContext.BaseDirectory, "app", "card-draft.js"), "text/javascript; charset=utf-8"));
app.MapGet("/api/health", () => Results.Ok(new { status = "ok", ranking = jevEnabled ? "jev" : "offline", jev = JevDonorRanker.LastResult, drafting = claudeEnabled ? "claude" : "template" }));
app.MapPost("/api/rank", async (RankingRequest request, IDonorRanker ranker, CancellationToken ct) =>
{
    if (request.AsOf == default || request.Limit is < 1 or > 25 || request.Donors is null)
        return Results.BadRequest("Supply asOf, limit (1–25) and donors.");

    var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach (var donor in request.Donors)
    {
        if (donor is null || string.IsNullOrWhiteSpace(donor.ConstituentId) ||
            !ids.Add(donor.ConstituentId) || donor.Gifts is null || donor.Contacts is null ||
            donor.Gifts.Any(g => g is null) || donor.Contacts.Any(c => c is null))
            return Results.BadRequest("Supply unique constituent IDs and non-null gift and contact lists.");
    }
    return Results.Ok(await ranker.RankAsync(request, ct));
});

app.Run();
