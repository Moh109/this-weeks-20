namespace ThisWeeks20.Outreach;

public sealed record StatusUpdate(string Status, string? Outcome = null);
public sealed record CardStatus(string ConstituentId, string Status, string? Outcome, DateTimeOffset UpdatedAt);

public interface IOutreachStore
{
    Task<IReadOnlyList<CardStatus>> ListAsync(Guid listId, CancellationToken ct);
    Task<CardStatus> SaveAsync(Guid listId, string constituentId, StatusUpdate update, CancellationToken ct);
}
