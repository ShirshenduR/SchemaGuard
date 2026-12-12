using SchemaGuard.Domain.Enums;

namespace SchemaGuard.Domain.Risk;

public sealed record RiskFinding(
    RiskLevel Level,
    string RuleId,
    string Title,
    string Message,
    string Recommendation,
    int Score,
    string? SourceFile = null,
    int? SourceLine = null,
    int? SourceColumn = null,
    string? DatabaseObject = null
);
