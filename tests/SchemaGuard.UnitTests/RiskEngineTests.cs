using SchemaGuard.Analysis.Risk;
using SchemaGuard.Domain.Changes;
using SchemaGuard.Domain.Enums;

namespace SchemaGuard.UnitTests;

public class RiskEngineTests
{
    [Fact]
    public void Evaluate_ShouldCreateExplainableColumnDeletionFinding()
    {
        var changes = new[]
        {
            new SchemaChange(
                SchemaObjectType.Column,
                SchemaOperation.Drop,
                "Email",
                "Users",
                "text",
                null,
                true,
                "Migrations/DropEmail.cs",
                12,
                4)
        };

        var report = new MigrationRiskEngine().Evaluate(changes);

        Assert.Single(report.Findings);
        Assert.Equal(RiskLevel.Medium, report.OverallLevel);
        Assert.Equal(25, report.OverallScore);
        Assert.Contains("Email", report.Findings[0].Message);
        Assert.NotEmpty(report.Findings[0].Recommendation);
    }

    [Fact]
    public void Evaluate_ShouldCapScoreAtOneHundred()
    {
        var changes = Enumerable.Range(1, 5)
            .Select(i => new SchemaChange(
                SchemaObjectType.Table,
                SchemaOperation.Drop,
                $"Table{i}",
                null,
                $"Table{i}",
                null,
                true))
            .ToList();

        var report = new MigrationRiskEngine().Evaluate(changes);

        Assert.Equal(100, report.OverallScore);
        Assert.Equal(RiskLevel.Critical, report.OverallLevel);
    }

    [Fact]
    public void Evaluate_ShouldReturnNoRiskForSafeChanges()
    {
        var changes = new[]
        {
            new SchemaChange(
                SchemaObjectType.Column,
                SchemaOperation.Add,
                "Status",
                "Orders",
                null,
                "text",
                false)
        };

        var report = new MigrationRiskEngine().Evaluate(changes);

        Assert.Empty(report.Findings);
        Assert.Equal(0, report.OverallScore);
        Assert.Equal(RiskLevel.None, report.OverallLevel);
    }
}
