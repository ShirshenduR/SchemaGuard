using System.Collections.Concurrent;
using SchemaGuard.Application.Analysis;

namespace SchemaGuard.Infrastructure.Analysis;

public sealed class InMemoryAnalysisRepository : IAnalysisRepository
{
    private readonly ConcurrentDictionary<string, StoredAnalysis> _results = new();

    public Task<string> SaveAsync(
        AnalysisResult result,
        string organizationId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentException.ThrowIfNullOrWhiteSpace(organizationId);
        var id = Guid.NewGuid().ToString("N");
        _results[id] = new StoredAnalysis(
            result,
            organizationId,
            DateTimeOffset.UtcNow);
        return Task.FromResult(id);
    }

    public Task<AnalysisResult?> GetAsync(
        string id,
        string organizationId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(organizationId);
        _results.TryGetValue(id, out var stored);
        return Task.FromResult(
            stored is not null &&
            string.Equals(stored.OrganizationId, organizationId, StringComparison.Ordinal)
                ? stored.Result
                : null);
    }

    public Task<IReadOnlyList<AnalysisHistoryItem>> ListAsync(
        string organizationId,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(organizationId);
        var items = _results
            .Where(pair => string.Equals(
                pair.Value.OrganizationId,
                organizationId,
                StringComparison.Ordinal))
            .Select(pair => new AnalysisHistoryItem(
                pair.Key,
                pair.Value.Result.OverallScore,
                pair.Value.Result.OverallLevel,
                pair.Value.CreatedAt))
            .OrderByDescending(item => item.CreatedAt)
            .Take(Math.Clamp(take, 1, 200))
            .ToList();

        return Task.FromResult<IReadOnlyList<AnalysisHistoryItem>>(items);
    }

    private sealed record StoredAnalysis(
        AnalysisResult Result,
        string OrganizationId,
        DateTimeOffset CreatedAt);
}
