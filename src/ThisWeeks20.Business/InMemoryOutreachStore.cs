using ThisWeeks20.Outreach;

namespace ThisWeeks20.Business;

// Demo only. Keep the last state per card, not a history of contact attempts.
public sealed class InMemoryOutreachStore : IOutreachStore
{
    private readonly Dictionary<(Guid List, string Id), CardStatus> _cards = new();
    private readonly object _gate = new();

    public Task<IReadOnlyList<CardStatus>> ListAsync(Guid listId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<CardStatus>>(_cards
                .Where(pair => pair.Key.List == listId)
                .Select(pair => pair.Value).OrderBy(card => card.ConstituentId).ToArray());
        }
    }

    public Task<CardStatus> SaveAsync(Guid listId, string constituentId, StatusUpdate update, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_gate)
        {
            var key = (listId, constituentId);
            if (_cards.TryGetValue(key, out var current) &&
                current.Status == update.Status && current.Outcome == update.Outcome)
                return Task.FromResult(current);

            var card = new CardStatus(constituentId, update.Status, update.Outcome, DateTimeOffset.UtcNow);
            if (update.Status == "To do") _cards.Remove(key);
            else _cards[key] = card;
            return Task.FromResult(card);
        }
    }
}
