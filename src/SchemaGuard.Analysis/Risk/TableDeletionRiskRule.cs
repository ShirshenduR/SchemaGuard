using SchemaGuard.Domain.Enums;
using SchemaGuard.Domain.Risk;

namespace SchemaGuard.Analysis.Risk;

public sealed class TableDeletionRiskRule : IMigrationRiskRule
{
    public string RuleId => "SCHEMA-002";

    public IReadOnlyList<RiskFinding> Evaluate(IReadOnlyList<Domain.Changes.SchemaChange> changes)
    {
        return changes
            .Where(c => c.ObjectType == SchemaObjectType.Table &&
                        c.Operation == SchemaOperation.Drop)
            .Select(c => new RiskFinding(
                RiskLevel.Critical,
                RuleId,
                $"Table {c.ObjectName} is being dropped",
                $"Dropping table '{c.ObjectName}' may break entities, queries, and endpoints that depend on it.",
                "Remove application dependencies first or keep a compatibility view/table until clients are migrated.",
                40,
                c.SourceFile,
                c.SourceLine,
                c.SourceColumn,
                c.ObjectName))
            .ToList();
    }
}
