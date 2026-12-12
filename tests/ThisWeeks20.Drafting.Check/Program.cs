// Offline checks for the Claude drafter. A fake model stands in for the provider.
// dotnet run --project tests/ThisWeeks20.Drafting.Check
// Optional paid live check (one request): set Anthropic__ApiKey, then add -- --live
using System.Text.Json;
using System.Text.Json.Serialization;
using ThisWeeks20.Business;
using ThisWeeks20.Drafting;

var failures = 0;
void Check(bool ok, string what) { Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {what}"); if (!ok) failures++; }

var template = new TemplateEmailDrafter();
var sample = new DraftRequest("card_failed", 25, 18, 65, "warm");
const string Good = """
    {"subject": "A quick note about your monthly gift",
     "body": "Hello [Name],\n\nYour $25 monthly gift has supported neighbours for 18 months. It looks like your card may not have gone through. If you'd like help, please contact the food bank through our usual channels. Please don't send payment details by email.\n\nWarmly,\nAlicia\nMontgomery County Food Bank"}
    """;

// 1. Missing key: no model is configured, so every draft is the template.
{
    var d = await new ClaudeEmailDrafter(null, template).DraftAsync(sample);
    Check(d.GeneratedBy == "template", "missing key returns the template");
}

// 2. Blocked fields: the API rejects unknown JSON fields, and the prompt carries only validated signals.
{
    var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };
    var blocked = false;
    try { JsonSerializer.Deserialize<DraftRequest>("""{"reasonCode":"lapsed","tone":"warm","display_name":"Jane Doe","zip":"20850"}""", options); }
    catch (JsonException) { blocked = true; }
    Check(blocked, "display_name and zip are rejected before drafting");

    var fake = new FakeModel(Good);
    await new ClaudeEmailDrafter(fake, template).DraftAsync(sample);
    var sent = fake.LastUser ?? "";
    var lines = sent.Split('\n').Select(l => l.Split(':')[0]).ToArray();
    Check(lines.SequenceEqual(["Reason", "Tone", "Monthly gift", "Months of giving history", "Days since last contact"]),
        "prompt holds only reason, tone and the three numeric signals");
}

// 3. Invalid reasons never reach the provider (thank-you and verification included).
foreach (var reason in new[] { "thank_you", "verify_payment", "" })
{
    var fake = new FakeModel(Good);
    var threw = false;
    try { await new ClaudeEmailDrafter(fake, template).DraftAsync(new DraftRequest(reason)); }
    catch (ArgumentException) { threw = true; }
    Check(threw && fake.Calls == 0, $"invalid reason '{reason}' rejected without a model call");
}
{
    var fake = new FakeModel(Good);
    var threw = false;
    try { await new ClaudeEmailDrafter(fake, template).DraftAsync(new DraftRequest("lapsed", Tone: "casual")); }
    catch (ArgumentException) { threw = true; }
    Check(threw && fake.Calls == 0, "unsupported tone rejected without a model call");
}

// 4. Successful model generation.
{
    var d = await new ClaudeEmailDrafter(new FakeModel(Good), template).DraftAsync(sample);
    Check(d.GeneratedBy == "claude" && d.Body.Contains("[Name]") && d.Subject.Length > 0, "valid model output is returned as claude");
}

// Fallbacks: anything other than a genuine, valid success returns the template.
async Task Falls(IDraftModel model, string what, TimeSpan? timeout = null)
{
    var d = await new ClaudeEmailDrafter(model, template, timeout).DraftAsync(sample);
    Check(d.GeneratedBy == "template", what);
}
await Falls(new FakeModel(null), "provider non-success (refusal, cut-off) falls back");
await Falls(new FakeModel(Good, delay: TimeSpan.FromSeconds(5)), "timeout falls back", TimeSpan.FromMilliseconds(100));
await Falls(new FakeModel(Good, error: new HttpRequestException("down")), "provider error falls back");
await Falls(new FakeModel("not json"), "non-JSON output falls back");
await Falls(new FakeModel(Good.Replace("[Name]", "Jane")), "missing [Name] placeholder falls back");
await Falls(new FakeModel(Good.Replace("Alicia\\n", "Bob\\n")), "not signed as Alicia falls back");
await Falls(new FakeModel(Good.Replace("$25", "$40")), "invented amount falls back");
await Falls(new FakeModel(Good.Replace("Please don't send payment details by email.", "Please reply with your card number so we can fix it.")),
    "request for payment details falls back");
await Falls(new FakeModel(Good.Replace("A quick note about your monthly gift", "Thank you for your gift")), "thank-you draft falls back");
await Falls(new FakeModel(Good.Replace("Your $25", string.Concat(Enumerable.Repeat("very ", 120)) + "Your $25")), "120+ words falls back");

// The caller cancelling is not a fallback case.
{
    using var cts = new CancellationTokenSource();
    var model = new FakeModel(Good, delay: TimeSpan.FromSeconds(5));
    var task = new ClaudeEmailDrafter(model, template).DraftAsync(sample, cts.Token);
    cts.CancelAfter(50);
    var cancelled = false;
    try { await task; } catch (OperationCanceledException) { cancelled = true; }
    Check(cancelled, "caller cancellation propagates");
}

// Optional live call. Costs one request.
if (args.Contains("--live"))
{
    var key = Environment.GetEnvironmentVariable("Anthropic__ApiKey");
    if (string.IsNullOrWhiteSpace(key)) Check(false, "live: set Anthropic__ApiKey");
    else
    {
        var d = await new ClaudeEmailDrafter(new AnthropicDraftModel(key), template, TimeSpan.FromSeconds(60)).DraftAsync(sample);
        Console.WriteLine($"--- live draft ({d.GeneratedBy})\n{d.Subject}\n\n{d.Body}\n---");
        Check(d.GeneratedBy == "claude", "live: Claude returned a valid draft");
    }
}

Console.WriteLine(failures == 0 ? "All drafting checks passed." : $"{failures} check(s) failed.");
return failures == 0 ? 0 : 1;

sealed class FakeModel(string? reply, TimeSpan? delay = null, Exception? error = null) : IDraftModel
{
    public int Calls { get; private set; }
    public string? LastUser { get; private set; }

    public async Task<string?> CompleteAsync(string system, string user, CancellationToken ct)
    {
        Calls++;
        LastUser = user;
        if (delay is { } d) await Task.Delay(d, ct);
        if (error is not null) throw error;
        return reply;
    }
}
