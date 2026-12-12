using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace ThisWeeks20.Storage;

/// <summary>Offline fallback: same listId for the same import and week, kept in memory.</summary>
public sealed class InMemoryWeeklyListStore : IWeeklyListStore
{
    private readonly ConcurrentDictionary<Guid, IReadOnlySet<string>> _members = new();

    public Task<Guid> SaveListAsync(string importKey, DateOnly weekStart,
        IReadOnlyList<ListMember> members, CancellationToken ct)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{importKey}|{weekStart:yyyy-MM-dd}"));
        var listId = new Guid(hash.AsSpan(0, 16));
        _members.GetOrAdd(listId, _ => members.Select(r => r.ConstituentId).ToHashSet(StringComparer.OrdinalIgnoreCase));
        return Task.FromResult(listId);
    }

    /// <summary>Lets an in-memory status store check membership before writing.</summary>
    public bool IsMember(Guid listId, string constituentId) =>
        _members.TryGetValue(listId, out var ids) && ids.Contains(constituentId);
}
