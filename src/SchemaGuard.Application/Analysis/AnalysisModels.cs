using SchemaGuard.Domain.Risk;

namespace SchemaGuard.Application.Analysis;

public sealed record AnalysisRequest(
    string MigrationDirectory,
    string SourceDirectory,
    int RiskThreshold = 50,
    string Format = "json",
    string? OrganizationId = null);

public sealed record AnalysisResult(
    IReadOnlyList<RiskFinding> Findings,
    IReadOnlyList<AnalysisDependency> Dependencies,
    IReadOnlyList<string> UnsupportedOperations,
    int OverallScore,
    Domain.Enums.RiskLevel OverallLevel,
    int RiskThreshold = 50,
    bool ThresholdExceeded = false);

public sealed record AnalysisDependency(
    string Symbol,
    string Kind,
    string File,
    int Line,
    int Column,
    string? DatabaseObject);

public sealed record AnalysisHistoryItem(
    string Id,
    int OverallScore,
    Domain.Enums.RiskLevel OverallLevel,
    DateTimeOffset CreatedAt);
