#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ThisWeeks20.Ranking;

// The backend groups histories by ID before invoking the ranker.
// Serialize using System.Text.Json with JsonSerializerDefaults.Web (camelCase).
public sealed record RankingRequest(
    DateOnly AsOf, int Limit, IReadOnlyList<DonorProfile> Donors);

public sealed record DonorProfile(
    string ConstituentId, string ConstituentType, bool HasEmail, bool HasPhone,
    [property: System.Text.Json.Serialization.JsonRequired] bool DoNotSolicit, string? AssignedTo, string? MonthlyStatus, decimal? MonthlyAmount,
    DateOnly? FirstGiftDate, DateOnly? LastGiftDate, decimal? LastGiftAmount,
    decimal? LifetimeGivingSince2024, bool? GaveFy26, bool? GaveFy27SoFar,
    decimal? VolunteerHoursLast12Mo, IReadOnlyList<Gift> Gifts,
    IReadOnlyList<Contact> Contacts);

public sealed record Gift(string GiftId, DateOnly GiftDate, decimal Amount,
    string PaymentMethod, string GiftType, string? AppealCode, string? AppealName);
public sealed record Contact(DateOnly Date, string ContactType, string Outcome, string StaffRole);

public sealed record Recommendation(
    string ConstituentId, int Rank, string ReasonCode, string Reason,
    string Action, IReadOnlyList<string> Evidence);

public interface IDonorRanker
{
    Task<IReadOnlyList<Recommendation>> RankAsync(
        RankingRequest request, CancellationToken cancellationToken = default);
}
