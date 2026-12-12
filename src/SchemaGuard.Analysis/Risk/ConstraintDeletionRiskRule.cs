using SchemaGuard.Domain.Enums;
using SchemaGuard.Domain.Risk;

namespace SchemaGuard.Analysis.Risk;

public sealed class ConstraintDeletionRiskRule : IMigrationRiskRule
{
    public string RuleId => "SCHEMA-004";

    public IReadOnlyList<RiskFinding> Evaluate(IReadOnlyList<Domain.Changes.SchemaChange> changes)
    {
        return changes
            .Where(c => c.ObjectType == SchemaObjectType.Constraint &&
                        c.Operation == SchemaOperation.Drop)
            .Select(c => new RiskFinding(
                RiskLevel.High,
                RuleId,
                $"Constraint {c.ObjectName} is being dropped",
                $"Constraint '{c.ObjectName}' on '{c.ParentObjectName}' is being removed.",
                "Verify referential-integrity and validation behavior before removing the constraint.",
                20,
                c.SourceFile,
                c.SourceLine,
                c.SourceColumn,
                c.ParentObjectName is null ? c.ObjectName : $"{c.ParentObjectName}.{c.ObjectName}"))
            .ToList();
    }
}
