using SchemaGuard.Application.Analysis;
using SchemaGuard.Domain.Enums;

namespace SchemaGuard.Api.Models;

public sealed class AnalysisForm
{
    public string MigrationDirectory { get; set; } = "./Migrations";
    public string SourceDirectory { get; set; } = "./samples/SampleStoreApi";
    public int RiskThreshold { get; set; } = 50;
}

public sealed record DashboardViewModel(
    IReadOnlyList<AnalysisHistoryItem> History,
    AnalysisForm Form,
    AnalysisResult? LatestResult,
    string? Error);

public sealed record AnalysisDetailsViewModel(
    string Id,
    AnalysisResult Result);
