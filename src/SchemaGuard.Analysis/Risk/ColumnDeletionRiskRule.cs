using SchemaGuard.Domain.Enums;
using SchemaGuard.Domain.Risk;

namespace SchemaGuard.Analysis.Risk;

public sealed class ColumnDeletionRiskRule : IMigrationRiskRule
{
    public string RuleId => "SCHEMA-001";

    public IReadOnlyList<RiskFinding> Evaluate(IReadOnlyList<Domain.Changes.SchemaChange> changes)
    {
        return changes
            .Where(c => c.ObjectType == SchemaObjectType.Column &&
                        c.Operation == SchemaOperation.Drop)
            .Select(c => new RiskFinding(
                RiskLevel.High,
                RuleId,
                $"Column {c.ParentObjectName}.{c.ObjectName} is being dropped",
                $"Dropping column '{c.ObjectName}' from table '{c.ParentObjectName}' may break application code.",
                "Verify every reference to the column and remove or migrate it in a safe, staged deployment.",
                25,
                c.SourceFile,
                c.SourceLine,
                c.SourceColumn,
                c.ParentObjectName is null ? c.ObjectName : $"{c.ParentObjectName}.{c.ObjectName}"))
            .ToList();
    }
}
