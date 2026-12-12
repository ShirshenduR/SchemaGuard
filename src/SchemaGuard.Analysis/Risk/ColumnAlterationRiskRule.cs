using SchemaGuard.Domain.Enums;
using SchemaGuard.Domain.Risk;

namespace SchemaGuard.Analysis.Risk;

public sealed class ColumnAlterationRiskRule : IMigrationRiskRule
{
    public string RuleId => "SCHEMA-003";

    public IReadOnlyList<RiskFinding> Evaluate(IReadOnlyList<Domain.Changes.SchemaChange> changes)
    {
        return changes
            .Where(c => c.ObjectType == SchemaObjectType.Column &&
                        c.Operation == SchemaOperation.Alter)
            .Select(c => new RiskFinding(
                RiskLevel.Medium,
                RuleId,
                $"Column {c.ParentObjectName}.{c.ObjectName} is being altered",
                $"Column '{c.ObjectName}' changes from '{c.OldValue}' to '{c.NewValue}'.",
                "Review CLR mappings, nullability, validation, and data conversion before deployment.",
                15,
                c.SourceFile,
                c.SourceLine,
                c.SourceColumn,
                c.ParentObjectName is null ? c.ObjectName : $"{c.ParentObjectName}.{c.ObjectName}"))
            .ToList();
    }
}
