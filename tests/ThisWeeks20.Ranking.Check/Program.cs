// Offline check of the Jev ranker against a fake System One server. No key, no network.
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ThisWeeks20.Business;
using ThisWeeks20.Ranking;

var fixture = Path.Combine(Root(), "docs/integration/request.json");
var request = JsonSerializer.Deserialize<RankingRequest>(File.ReadAllText(fixture), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
var asOf = request.AsOf;
DonorProfile D(string id, string? monthly, decimal? amt, bool fy26, bool fy27, bool dns = false, bool email = true) =>
    new(id, "Individual", email, true, dns, null, monthly, amt, asOf.AddDays(-400), asOf.AddDays(-200), 100m, 500m, fy26, fy27, 0m, [], []);
var donors = request.Donors.Concat([
    D("C900010", null, null, true, false), D("C900011", null, null, true, false),
    D("C900012", "Card failed", 50m, true, false), D("C900013", null, null, true, false, dns: true)]).ToList();
var req = request with { Donors = donors };
var offline = new SampleDonorRanker();
var baseline = await offline.RankAsync(req);
var failures = 0;
void Check(bool ok, string what) { Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {what}"); if (!ok) failures++; }

// Fake Jev: lapsed C900011 is "Very high", everything else "Low".
string? sentBody = null;
var fake = new Fake(body =>
{
    sentBody = body;
    var q = JsonNode.Parse(body)!["questions"]!.AsObject();
    var answers = new JsonObject();
    foreach (var (k, _) in q)
    {
        var top = k.EndsWith("C900011") ? 4 : 0;
        answers[k] = new JsonObject { ["type"] = "score", ["score"] = top, ["confidence"] = 0.9,
            ["probabilities"] = new JsonObject(Enumerable.Range(0, 5).Select(i => KeyValuePair.Create(i.ToString(), (JsonNode?)(i == top ? 0.9 : 0.025)))) };
    }
    return new JsonObject { ["model"] = "fake", ["answers"] = answers }.ToJsonString();
});
var opts = new JevOptions("test-key", "https://jev.test/v1/systemone", "typesafe/jev-1.13", TimeSpan.FromSeconds(5));
var ranked = await new JevDonorRanker(offline, new HttpClient(fake), opts).RankAsync(req);
var reviews = baseline.Count(r => r.Action == "review");
Check(ranked.Take(reviews).All(r => r.Action == "review"), "reviews stay first");
Check(ranked[reviews].ConstituentId == "C900011", "Jev's top pick leads the outreach list");
Check(ranked.Select(r => r.Rank).SequenceEqual(Enumerable.Range(1, ranked.Count)), "ranks are consecutive");
Check(ranked.Select(r => r.ConstituentId).Distinct().Count() == ranked.Count, "IDs are unique");
Check(ranked.All(r => r.ConstituentId != "C900013"), "do-not-solicit donor never reaches Jev or the list");
Check(ranked.Where(r => r.Action != "review").All(r => r.Evidence.Any(e => e.StartsWith("Jev priority"))), "outreach rows show Jev evidence");
Check(sentBody is not null && !sentBody.Contains("display_name") && !sentBody.Contains("zip") && !sentBody.Contains("G55"), "request carries no names, ZIPs or gift IDs");
Check(fake.Auth == "Bearer test-key", "key sent only as a bearer header");

var down = await new JevDonorRanker(offline, new HttpClient(new Fake(_ => throw new HttpRequestException("down"))), opts).RankAsync(req);
Check(down.Select(r => r.ConstituentId).SequenceEqual(baseline.Select(r => r.ConstituentId)), "Jev down: offline order returned");
var slow = await new JevDonorRanker(offline, new HttpClient(new Fake(_ => { Thread.Sleep(1500); return "{}"; })), opts with { Timeout = TimeSpan.FromMilliseconds(300) }).RankAsync(req);
Check(slow.Select(r => r.ConstituentId).SequenceEqual(baseline.Select(r => r.ConstituentId)), "Jev timeout: offline order returned");
var noKey = await new JevDonorRanker(offline, new HttpClient(fake), opts with { ApiKey = null }).RankAsync(req);
Check(noKey.Select(r => r.ConstituentId).SequenceEqual(baseline.Select(r => r.ConstituentId)), "no key: offline order returned");
var flaky = new Fake(body =>
{
    var q = JsonNode.Parse(body)!["questions"]!.AsObject(); var answers = new JsonObject(); var rnd = Random.Shared;
    foreach (var (k, _) in q) answers[k] = new JsonObject { ["type"] = "score", ["score"] = rnd.Next(5), ["confidence"] = 0.5 };
    return new JsonObject { ["answers"] = answers }.ToJsonString();
});
var runs = new List<string>();
for (var i = 0; i < 5; i++)
    runs.Add(string.Join(",", (await new JevDonorRanker(offline, new HttpClient(flaky), opts).RankAsync(req with { Limit = 3 })).Select(r => r.ConstituentId).Order()));
Check(runs.Distinct().Count() == 1 && runs[0] == string.Join(",", (await offline.RankAsync(req with { Limit = 3 })).Select(r => r.ConstituentId).Order()),
    "list membership is the same on every load, even when Jev scores change");
var limited = await new JevDonorRanker(offline, new HttpClient(fake), opts).RankAsync(req with { Limit = 2 });
Check(limited.Count == 2, "limit respected");

Console.WriteLine(failures == 0 ? "All ranking checks passed." : $"{failures} check(s) failed.");
return failures == 0 ? 0 : 1;

static string Root() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(d!.FullName, "ThisWeeks20.sln"))) d = d.Parent; return d.FullName; }

sealed class Fake(Func<string, string> respond) : HttpMessageHandler
{
    public string? Auth;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
    {
        Auth = r.Headers.Authorization?.ToString();
        var body = await r.Content!.ReadAsStringAsync(ct);
        var text = await Task.Run(() => respond(body), ct);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(text, Encoding.UTF8, "application/json") };
    }
}
