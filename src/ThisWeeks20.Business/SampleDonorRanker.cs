using ThisWeeks20.Ranking;

namespace ThisWeeks20.Business;

/// <summary>Offline contract example for integration. Replace registration with Joe’s ranker.</summary>
public sealed class SampleDonorRanker : IDonorRanker
{
    public Task<IReadOnlyList<Recommendation>> RankAsync(
        RankingRequest request, CancellationToken cancellationToken = default)
    {
        var results = new List<Recommendation>();
        var candidates = request.Donors
            .Where(d => !d.DoNotSolicit && (d.HasEmail || d.HasPhone))
            .Where(d => !d.Contacts.Any(c => DaysSince(c.Date) is >= 0 and < 30))
            .OrderByDescending(d => d.MonthlyStatus == "Card failed")
            .ThenByDescending(d => d.MonthlyAmount ?? 0)
            .ThenBy(d => d.ConstituentId, StringComparer.Ordinal);

        foreach (var donor in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var channel = donor.HasEmail ? "email" : "call";
            if (donor.MonthlyStatus == "Card failed")
            {
                var recent = donor.Gifts.Any(g => DaysSince(g.GiftDate) is >= 0 and < 7 &&
                    g.Amount > 0 && g.GiftType == "Recurring");
                results.Add(recent
                    ? new(donor.ConstituentId, results.Count + 1, "verify_payment",
                        "Verify recent giving before outreach.", "review",
                        ["Card failed", "Recurring gift in the last seven days"])
                    : new(donor.ConstituentId, results.Count + 1, "card_failed",
                        "Review the monthly payment interruption.", channel, ["Card failed"]));
            }
            else if (donor.GaveFy26 == true && donor.GaveFy27SoFar == false)
            {
                results.Add(new(donor.ConstituentId, results.Count + 1, "lapsed",
                    "Gave last fiscal year but not this year.", channel, ["FY26 gift", "No FY27 gift"]));
            }
            if (results.Count >= request.Limit) break;
        }
        return Task.FromResult<IReadOnlyList<Recommendation>>(results);

        int DaysSince(DateOnly date) => request.AsOf.DayNumber - date.DayNumber;
    }
}
