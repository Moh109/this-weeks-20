using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using ThisWeeks20.Ranking;

namespace ThisWeeks20.Business;

public sealed record JevOptions(string? ApiKey, string BaseUrl, string Model, TimeSpan Timeout)
{
    public bool Enabled => !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(BaseUrl);
}

/// <summary>
/// Eligibility and reason codes come from the offline ranker (opt-outs, unreachable donors
/// and recent contacts are already removed). Jev (TypeSafe System One) then scores how much
/// a personal contact matters this week, using derived numbers and categories only.
/// With Jev, reviews go first. Without Jev (no key, error, timeout) the offline order is returned unchanged.
/// </summary>
public sealed class JevDonorRanker(IDonorRanker offline, HttpClient http, JevOptions options) : IDonorRanker
{
    /// <summary>Last Jev outcome for /api/health: "ok", "not called yet", or an error class. Never holds secrets.</summary>
    public static string LastResult { get; private set; } = "not called yet";

    private static readonly string[] Levels = ["Low", "Below average", "Average", "High", "Very high"];

    public async Task<IReadOnlyList<Recommendation>> RankAsync(RankingRequest request, CancellationToken ct = default)
    {
        // The offline ranker decides WHO is on the list (deterministic, so the weekly list and its
        // saved progress stay the same on every load). Jev only decides the ORDER within it.
        var pool = await offline.RankAsync(request, ct);
        var reviews = pool.Where(r => r.Action == "review").ToList();
        var outreach = pool.Where(r => r.Action != "review").ToList();
        if (!options.Enabled || outreach.Count < 2) return Renumber(pool, request.Limit);

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(options.Timeout);
            var donors = request.Donors.ToDictionary(d => d.ConstituentId, StringComparer.OrdinalIgnoreCase);
            var scores = await ScoreAsync(request.AsOf, outreach, donors, timeout.Token);
            if (scores.Count != outreach.Count) { LastResult = "incomplete answers"; return Renumber(pool, request.Limit); }
            LastResult = "ok";

            var ordered = outreach
                .Select((r, i) => (r, i, s: scores[r.ConstituentId]))
                .OrderByDescending(x => x.s.Expected).ThenBy(x => x.i)
                .Select(x => x.r with
                {
                    Evidence = [.. x.r.Evidence, $"Jev priority: {Levels[x.s.Level]} ({Math.Round(x.s.Confidence * 100)}% confidence)"]
                });
            return Renumber(reviews.Concat(ordered), request.Limit);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException
                                     or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            if (ct.IsCancellationRequested) throw;
            LastResult = e is TaskCanceledException ? "timeout" : e.GetType().Name + ": " + e.Message;
            return Renumber(pool, request.Limit);   // exact offline order, no Jev evidence
        }
    }

    private async Task<Dictionary<string, (int Level, double Expected, double Confidence)>> ScoreAsync(
        DateOnly asOf, IReadOnlyList<Recommendation> outreach, IReadOnlyDictionary<string, DonorProfile> donors,
        CancellationToken ct)
    {
        var state = new JsonObject
        {
            ["task"] = "Weekly outreach for a part-time donor relations coordinator at a county food bank.",
            ["as_of"] = asOf.ToString("yyyy-MM-dd"),
            ["donors"] = new JsonObject(outreach.Select(r =>
                KeyValuePair.Create(r.ConstituentId, (JsonNode?)Signals(asOf, r, donors[r.ConstituentId]))))
        };
        var questions = new JsonObject();
        foreach (var r in outreach)
            questions[Key(r.ConstituentId)] = new JsonObject
            {
                ["type"] = "score",
                ["instructions"] = $"For donor {r.ConstituentId} in state.donors: how much does a personal call or email " +
                    "this week matter? Weigh money at risk (a failed monthly card, last year's giving not yet repeated), " +
                    "the size and recency of giving, and engagement such as volunteering.",
                ["criteria"] = new JsonArray(Levels.Select(l => (JsonNode?)l).ToArray())
            };

        using var msg = new HttpRequestMessage(HttpMethod.Post, options.BaseUrl)
        {
            Content = JsonContent.Create(new JsonObject { ["model"] = options.Model, ["state"] = state, ["questions"] = questions })
        };
        msg.Headers.Authorization = new("Bearer", options.ApiKey);
        using var res = await http.SendAsync(msg, ct);
        if (!res.IsSuccessStatusCode) throw new HttpRequestException($"Jev returned {(int)res.StatusCode}.");

        var answers = (await res.Content.ReadFromJsonAsync<JsonObject>(ct))?["answers"]?.AsObject()
            ?? throw new JsonException("Jev response has no answers.");
        var result = new Dictionary<string, (int, double, double)>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in outreach)
        {
            var a = answers[Key(r.ConstituentId)] ?? throw new KeyNotFoundException(r.ConstituentId);
            result[r.ConstituentId] = ReadScore(a);
        }
        return result;
    }

    /// <summary>Approved derived signals only: no names, ZIPs, free text, gift IDs or contact details.</summary>
    internal static JsonObject Signals(DateOnly asOf, Recommendation r, DonorProfile d)
    {
        int? DaysSince(DateOnly? x) => x is null ? null : asOf.DayNumber - x.Value.DayNumber;
        var lastContact = d.Contacts.Count == 0 ? (DateOnly?)null : d.Contacts.Max(c => c.Date);
        var yearAgo = asOf.AddDays(-365);
        return new JsonObject
        {
            ["reason_code"] = r.ReasonCode,
            ["channel"] = r.Action,
            ["donor_type"] = d.ConstituentType,
            ["monthly_status"] = d.MonthlyStatus,
            ["monthly_amount"] = d.MonthlyAmount,
            ["last_gift_amount"] = d.LastGiftAmount,
            ["days_since_last_gift"] = DaysSince(d.LastGiftDate),
            ["days_since_first_gift"] = DaysSince(d.FirstGiftDate),
            ["giving_last_12_months"] = d.Gifts.Where(g => g.GiftDate > yearAgo).Sum(g => g.Amount),
            ["gifts_last_12_months"] = d.Gifts.Count(g => g.GiftDate > yearAgo && g.Amount > 0),
            ["lifetime_giving_since_2024"] = d.LifetimeGivingSince2024,
            ["gave_last_fiscal_year"] = d.GaveFy26,
            ["gave_this_fiscal_year"] = d.GaveFy27SoFar,
            ["volunteer_hours_last_12_months"] = d.VolunteerHoursLast12Mo,
            ["days_since_last_contact"] = DaysSince(lastContact)
        };
    }

    /// <summary>Score answers carry an index 0–4 and probabilities per level.</summary>
    internal static (int Level, double Expected, double Confidence) ReadScore(JsonNode a)
    {
        var probs = a["probabilities"]?.AsObject();
        if (probs is { Count: > 0 })
        {
            double expected = 0, best = -1; int level = 0;
            foreach (var (k, v) in probs)
            {
                var i = int.Parse(k); var p = v!.GetValue<double>();
                expected += i * p;
                if (p > best) (best, level) = (p, i);
            }
            return (Math.Clamp(level, 0, Levels.Length - 1), expected, a["confidence"]?.GetValue<double>() ?? best);
        }
        var s = a["score"]!.GetValue<double>();
        var idx = (int)Math.Clamp(Math.Round(s <= 1 && s % 1 != 0 ? s * (Levels.Length - 1) : s), 0, Levels.Length - 1);
        return (idx, idx, a["confidence"]?.GetValue<double>() ?? 0);
    }

    private static string Key(string id) => "priority_" + id;

    private static IReadOnlyList<Recommendation> Renumber(IEnumerable<Recommendation> recs, int limit) =>
        recs.Take(limit).Select((r, i) => r with { Rank = i + 1 }).ToList();
}
