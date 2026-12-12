namespace ThisWeeks20.Drafting;

// Only categorical and numeric signals. Never pass donor details or arbitrary prompts.
public sealed record DraftRequest(
    string ReasonCode,
    decimal? MonthlyAmount = null,
    int? GivingHistoryMonths = null,
    int? DaysSinceLastContact = null,
    string Tone = "warm")
{
    public bool IsValid() =>
        ReasonCode is "card_failed" or "lapsed" or "new_donor" or "volunteer_donor"
        && Tone is "warm" or "brief" or "formal"
        && MonthlyAmount is not < 0
        && GivingHistoryMonths is not < 0
        && DaysSinceLastContact is not < 0;
}

public sealed record EmailDraft(string Subject, string Body, string GeneratedBy);

public interface IEmailDrafter
{
    Task<EmailDraft> DraftAsync(DraftRequest request, CancellationToken cancellationToken = default);
}
