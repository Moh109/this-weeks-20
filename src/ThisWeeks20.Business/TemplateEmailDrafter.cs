using ThisWeeks20.Drafting;

namespace ThisWeeks20.Business;

/// <summary>Local fallback for Alicia's review. No network access or delivery.</summary>
public sealed class TemplateEmailDrafter : IEmailDrafter
{
    public Task<EmailDraft> DraftAsync(DraftRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!request.IsValid()) throw new ArgumentException("Unsupported draft signals.", nameof(request));

        var (subject, message) = request.ReasonCode switch
        {
            "card_failed" => ("A quick note about your monthly support",
                "We noticed a possible issue with your monthly gift. If you need help reviewing it, please contact the food bank through our usual channels. Please don’t send payment details by email."),
            "lapsed" => ("An update from Montgomery County Food Bank",
                "Would you like an update on what’s happening at the food bank and how to get involved this season?"),
            "new_donor" => ("Getting to know the food bank",
                "Which part of our work would you like to hear more about? I’d be happy to share an update on a program that interests you."),
            "volunteer_donor" => ("A visit to the food bank",
                "Would you be interested in a tour of the food bank? I’d be happy to help arrange a visit."),
            _ => throw new ArgumentOutOfRangeException(nameof(request))
        };
        var greeting = request.Tone == "formal" ? "Dear [Name]," : "Hello [Name],";
        var closing = request.Tone switch { "formal" => "Sincerely,", "brief" => "Best,", _ => "Warmly," };
        var body = $"{greeting}\n\n{message}\n\n{closing}\nAlicia\nMontgomery County Food Bank";
        return Task.FromResult(new EmailDraft(subject, body, "template"));
    }
}
