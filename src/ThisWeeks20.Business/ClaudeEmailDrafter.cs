using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ThisWeeks20.Drafting;

namespace ThisWeeks20.Business;

/// <summary>One call to a text model. Returns null when the provider did not succeed.</summary>
public interface IDraftModel
{
    Task<string?> CompleteAsync(string system, string user, CancellationToken cancellationToken);
}

/// <summary>
/// Claude-backed drafter. Sends only validated numeric and categorical fields, checks the reply,
/// and returns the template draft on timeout, missing key, provider failure or invalid output.
/// </summary>
public sealed partial class ClaudeEmailDrafter : IEmailDrafter
{
    public const int MaxWords = 120;

    private readonly IDraftModel? _model;
    private readonly TemplateEmailDrafter _fallback;
    private readonly TimeSpan _timeout;
    private readonly ILogger _logger;

    /// <param name="model">Null when no API key is configured; every request then uses the template.</param>
    public ClaudeEmailDrafter(IDraftModel? model, TemplateEmailDrafter fallback, TimeSpan? timeout = null, ILogger? logger = null)
    {
        _model = model;
        _fallback = fallback;
        _timeout = timeout ?? TimeSpan.FromSeconds(30);
        _logger = logger ?? NullLogger.Instance;
    }

    public async Task<EmailDraft> DraftAsync(DraftRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Invalid reasons (including thank-you or verification) never reach the provider.
        if (!request.IsValid()) throw new ArgumentException("Unsupported draft signals.", nameof(request));
        if (_model is null) return await _fallback.DraftAsync(request, cancellationToken);

        string? reply;
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            timeout.CancelAfter(_timeout);
            try
            {
                reply = await _model.CompleteAsync(SystemPrompt, BuildUserPrompt(request), timeout.Token);
                if (reply is null) _logger.LogWarning("Claude draft fell back: provider did not finish the turn.");
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                reply = null; // our timeout, not the caller's
                _logger.LogWarning("Claude draft fell back: timed out after {Timeout}.", _timeout);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                reply = null; // network or provider error
                _logger.LogWarning("Claude draft fell back: provider error {Error}.", ex.GetType().Name);
            }
        }

        EmailDraft? draft = null;
        if (reply is not null)
        {
            draft = Validate(reply, request, out var rejected);
            // Log the rule only, never the draft text.
            if (draft is null) _logger.LogWarning("Claude draft fell back: output failed check '{Rule}'.", rejected);
        }
        return draft ?? await _fallback.DraftAsync(request, cancellationToken);
    }

    internal const string SystemPrompt = """
        You draft short donor outreach emails for Alicia at Montgomery County Food Bank. Alicia reviews and sends every email herself.

        Rules:
        - Address the donor as [Name]; never invent a name.
        - Sign off with a closing line, then "Alicia" on its own line.
        - Keep the body under 120 words.
        - Use only the facts given. Don't invent amounts, dates, programs or giving history. You may leave the numbers out.
        - Never ask for card numbers, bank details or any payment details by email. For a failed card, point the donor to the food bank's usual channels.
        - This is not a thank-you note and not an identity or payment verification request.
        - Match the requested tone: warm (friendly, personal), formal (polite, "Dear [Name],"), or brief (two or three sentences).

        Reply with JSON only: {"subject": "...", "body": "..."}.
        """;

    // Only the five validated fields from DraftRequest are serialized; nothing else can reach the prompt.
    internal static string BuildUserPrompt(DraftRequest r)
    {
        var reason = r.ReasonCode switch
        {
            "card_failed" => "their monthly card gift may have failed",
            "lapsed" => "they have stopped giving and we'd like to reconnect",
            "new_donor" => "they recently started giving",
            "volunteer_donor" => "they both volunteer and give",
            _ => throw new ArgumentOutOfRangeException(nameof(r))
        };
        var lines = new List<string> { $"Reason: {r.ReasonCode} ({reason})", $"Tone: {r.Tone}" };
        if (r.MonthlyAmount is { } amount) lines.Add($"Monthly gift: {amount.ToString("0.##", CultureInfo.InvariantCulture)} USD");
        if (r.GivingHistoryMonths is { } months) lines.Add($"Months of giving history: {months}");
        if (r.DaysSinceLastContact is { } days) lines.Add($"Days since last contact: {days}");
        return string.Join('\n', lines);
    }

    /// <summary>Returns a draft only when the model output meets every rule; otherwise null.</summary>
    internal static EmailDraft? Validate(string reply, DraftRequest request) => Validate(reply, request, out _);

    internal static EmailDraft? Validate(string reply, DraftRequest request, out string rejected)
    {
        string? subject, body;
        try
        {
            using var doc = JsonDocument.Parse(reply);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) { rejected = "json"; return null; }
            subject = doc.RootElement.TryGetProperty("subject", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString()?.Trim() : null;
            body = doc.RootElement.TryGetProperty("body", out var b) && b.ValueKind == JsonValueKind.String ? b.GetString()?.Trim() : null;
        }
        catch (JsonException) { rejected = "json"; return null; }

        rejected =
            string.IsNullOrWhiteSpace(subject) || subject.Length > 120 || subject.Contains('\n') ? "subject" :
            string.IsNullOrWhiteSpace(body) ? "body" :
            Words().Matches(body).Count >= MaxWords ? "under 120 words" :
            !body.Contains("[Name]") ? "[Name] placeholder" :
            !SignedAlicia().IsMatch(body) ? "signed Alicia" :
            AsksForPayment().IsMatch(body) || AsksForPayment().IsMatch(subject) ? "no payment details" :
            ThankYouOrVerify().IsMatch(subject) ? "no thank-you or verification" :
            !NumbersAreGiven(subject + "\n" + body, request) ? "no invented numbers" :
            "";
        return rejected == "" ? new EmailDraft(subject!, body!, "claude") : null;
    }

    // Any number in the draft must be one the request supplied, so the model can't invent giving facts.
    private static bool NumbersAreGiven(string text, DraftRequest r)
    {
        var allowed = new HashSet<decimal>();
        if (r.MonthlyAmount is { } a) allowed.Add(a);
        if (r.GivingHistoryMonths is { } m) allowed.Add(m);
        if (r.DaysSinceLastContact is { } d) allowed.Add(d);
        foreach (Match n in Numbers().Matches(text))
        {
            if (!decimal.TryParse(n.Value.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out var value)) return false;
            if (!allowed.Contains(value)) return false;
        }
        return true;
    }

    [GeneratedRegex(@"\S+")]
    private static partial Regex Words();

    [GeneratedRegex(@"\n\s*Alicia\s*(\n.*)?$", RegexOptions.Singleline)]
    private static partial Regex SignedAlicia();

    // A request for payment details, unless it's the "don't send ..." warning.
    [GeneratedRegex(@"(?<!(don['’]t|do not|never|please don['’]t)\s+)\b(send|reply with|provide|share|enter|confirm|update|include)\b[^.?!\n]{0,40}\b(card number|card details|cvv|security code|expiry|expiration|bank details|account number|routing number|payment details|payment information|pin)\b", RegexOptions.IgnoreCase)]
    private static partial Regex AsksForPayment();

    [GeneratedRegex(@"\b(thank you|thanks|verify|verification)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ThankYouOrVerify();

    [GeneratedRegex(@"\d[\d,]*(\.\d+)?")]
    private static partial Regex Numbers();
}
