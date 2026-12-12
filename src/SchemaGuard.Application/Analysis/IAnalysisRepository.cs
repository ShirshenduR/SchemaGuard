namespace SchemaGuard.Application.Analysis;

public interface IAnalysisRepository
{
    Task<string> SaveAsync(
        AnalysisResult result,
        string organizationId,
        CancellationToken cancellationToken = default);
    Task<AnalysisResult?> GetAsync(
        string id,
        string organizationId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AnalysisHistoryItem>> ListAsync(
        string organizationId,
        int take = 50,
        CancellationToken cancellationToken = default);
}
