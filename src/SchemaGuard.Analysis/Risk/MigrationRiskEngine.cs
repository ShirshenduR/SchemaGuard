using SchemaGuard.Domain.Changes;
using SchemaGuard.Domain.Enums;
using SchemaGuard.Domain.Risk;

namespace SchemaGuard.Analysis.Risk;

public sealed class MigrationRiskEngine
{
    private readonly IReadOnlyList<IMigrationRiskRule> _rules;

    public MigrationRiskEngine(IEnumerable<IMigrationRiskRule>? rules = null)
    {
        _rules = rules?.ToList() ?? [
            new ColumnDeletionRiskRule(),
            new TableDeletionRiskRule(),
            new ColumnAlterationRiskRule(),
            new ConstraintDeletionRiskRule()
        ];
    }

    public MigrationRiskReport Evaluate(IReadOnlyList<SchemaChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);

        var findings = _rules
            .SelectMany(rule => rule.Evaluate(changes))
            .OrderByDescending(finding => finding.Score)
            .ThenBy(finding => finding.SourceFile, StringComparer.Ordinal)
            .ThenBy(finding => finding.SourceLine)
            .ToList();

        var score = Math.Min(100, findings.Sum(finding => finding.Score));
        var level = score switch
        {
            >= 80 => RiskLevel.Critical,
            >= 50 => RiskLevel.High,
            >= 25 => RiskLevel.Medium,
            > 0 => RiskLevel.Low,
            _ => RiskLevel.None
        };

        return new MigrationRiskReport(findings, score, level);
    }
}
