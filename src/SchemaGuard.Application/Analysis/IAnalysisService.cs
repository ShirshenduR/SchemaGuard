namespace SchemaGuard.Application.Analysis;

public interface IAnalysisService
{
    Task<AnalysisResult> AnalyzeAsync(
        AnalysisRequest request,
        CancellationToken cancellationToken = default);
}
