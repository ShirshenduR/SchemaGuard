using SchemaGuard.Domain.Changes;
using SchemaGuard.Domain.Risk;

namespace SchemaGuard.Analysis.Risk;

public interface IMigrationRiskRule
{
    string RuleId { get; }
    IReadOnlyList<RiskFinding> Evaluate(IReadOnlyList<SchemaChange> changes);
}
