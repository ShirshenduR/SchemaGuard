
using SchemaGuard.Analysis.MigrationAnalyzer;
using SchemaGuard.Domain.Enums;

namespace SchemaGuard.UnitTests;

public class MigrationAnalyzerTests
{
    private readonly EfMigrationAnalyzer _analyzer = new();

    [Fact]
    public void Analyze_ShouldDetectDroppedColumn()
    {
        const string migration = """
            migrationBuilder.DropColumn(
                name: "CustomerEmail",
                table: "Orders");
            """;

        var result = _analyzer.Analyze(migration);

        var change = Assert.Single(result.Changes);

        Assert.Equal(SchemaObjectType.Column, change.ObjectType);
        Assert.Equal(SchemaOperation.Drop, change.Operation);
        Assert.Equal("CustomerEmail", change.ObjectName);
        Assert.Equal("Orders", change.ParentObjectName);
        Assert.True(change.IsDestructive);
    }

    [Fact]
    public void Analyze_ShouldDetectAddedColumn()
    {
        const string migration = """
            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "Orders",
                nullable: true);
            """;

        var result = _analyzer.Analyze(migration);

        var change = Assert.Single(result.Changes);

        Assert.Equal(SchemaOperation.Add, change.Operation);
        Assert.Equal("Status", change.ObjectName);
        Assert.Equal("string", change.NewValue);
    }

    [Fact]
    public void Analyze_ShouldDetectRenamedColumn()
    {
        const string migration = """
            migrationBuilder.RenameColumn(
                name: "Email",
                table: "Users",
                newName: "CustomerEmail");
            """;

        var result = _analyzer.Analyze(migration);

        var change = Assert.Single(result.Changes);

        Assert.Equal(SchemaOperation.Rename, change.Operation);
        Assert.Equal("Email", change.ObjectName);
        Assert.Equal("CustomerEmail", change.NewValue);
    }

    [Fact]
    public void Analyze_ShouldFlagRawSqlForReview()
    {
        const string migration = """
            migrationBuilder.Sql(
                "UPDATE Orders SET Status = 'Pending'");
            """;

        var result = _analyzer.Analyze(migration);

        Assert.Empty(result.Changes);
        Assert.Contains(
            result.UnsupportedOperations,
            message => message.Contains("Raw SQL"));
    }

    [Fact]
    public void Analyze_ShouldDetectDroppedTable()
    {
        const string migration = """
            migrationBuilder.DropTable(name: "Orders");
            """;

        var result = _analyzer.Analyze(migration);

        var change = Assert.Single(result.Changes);

        Assert.Equal(SchemaObjectType.Table, change.ObjectType);
        Assert.Equal(SchemaOperation.Drop, change.Operation);
        Assert.True(change.IsDestructive);
    }

    [Fact]
    public void Analyze_ShouldPreserveSourceLocation()
    {
        const string migration =
            "migrationBuilder.DropTable(name: \"Orders\");";

        var result = _analyzer.Analyze(
            migration,
            "Migrations/20261212_DropOrders.cs");

        var change = Assert.Single(result.Changes);

        Assert.Equal(
            "Migrations/20261212_DropOrders.cs",
            change.SourceFile);
        Assert.Equal(1, change.SourceLine);
        Assert.Equal(1, change.SourceColumn);
    }

    [Fact]
    public void Analyze_ShouldReadPositionalArguments()
    {
        const string migration =
            "migrationBuilder.DropColumn(\"Email\", \"Users\");";

        var result = _analyzer.Analyze(migration);

        var change = Assert.Single(result.Changes);
        Assert.Equal("Email", change.ObjectName);
        Assert.Equal("Users", change.ParentObjectName);
    }

    [Fact]
    public void Analyze_ShouldFlagUnsupportedMigrationOperation()
    {
        const string migration =
            "migrationBuilder.ExecuteProcedure(\"RefreshOrders\");";

        var result = _analyzer.Analyze(migration);

        Assert.Empty(result.Changes);
        Assert.Contains(
            result.UnsupportedOperations,
            message => message.Contains("ExecuteProcedure"));
    }

    [Fact]
    public void Analyze_ShouldIgnoreMalformedOperation()
    {
        const string migration =
            "migrationBuilder.DropColumn(table: \"Users\");";

        var result = _analyzer.Analyze(migration);

        Assert.Empty(result.Changes);
    }
}
