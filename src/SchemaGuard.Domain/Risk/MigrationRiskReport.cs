using SchemaGuard.Domain.Enums;

namespace SchemaGuard.Domain.Risk;

public sealed record MigrationRiskReport(
    IReadOnlyList<RiskFinding> Findings,
    int OverallScore,
    RiskLevel OverallLevel
);
