
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SchemaGuard.Domain.Changes;
using SchemaGuard.Domain.Enums;

namespace SchemaGuard.Analysis.MigrationAnalyzer;

public sealed class EfMigrationAnalyzer
{
    private static readonly HashSet<string> SupportedOperations =
    [
        "AddColumn",
        "DropColumn",
        "AlterColumn",
        "RenameColumn",
        "CreateTable",
        "DropTable",
        "RenameTable",
        "CreateIndex",
        "DropIndex",
        "AddPrimaryKey",
        "DropPrimaryKey",
        "AddForeignKey",
        "DropForeignKey"
    ];

    public MigrationAnalysisResult Analyze(string sourceCode)
        => Analyze(sourceCode, sourceFile: null);

    public MigrationAnalysisResult Analyze(string sourceCode, string? sourceFile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceCode);

        var syntaxTree = CSharpSyntaxTree.ParseText(
            sourceCode,
            path: sourceFile ?? string.Empty);
        var root = syntaxTree.GetRoot();

        var changes = new List<SchemaChange>();
        var unsupported = new List<string>();

        var invocations = root.DescendantNodes()
            .OfType<InvocationExpressionSyntax>();

        foreach (var invocation in invocations)
        {
            if (invocation.Expression is not MemberAccessExpressionSyntax member)
                continue;

            // Generated EF Core migrations normally use migrationBuilder.
            if (member.Expression is not IdentifierNameSyntax receiver ||
                receiver.Identifier.ValueText != "migrationBuilder")
            {
                continue;
            }

            var methodName = member.Name.Identifier.ValueText;

            if (!SupportedOperations.Contains(methodName))
            {
                if (methodName == "Sql")
                    unsupported.Add("Raw SQL migration requires manual review.");
                else
                    unsupported.Add($"Unsupported EF Core migration operation: {methodName}.");

                continue;
            }

            var lineSpan = invocation.SyntaxTree.GetLineSpan(invocation.Span);
            var sourceLine = lineSpan.StartLinePosition.Line + 1;
            var sourceColumn = lineSpan.StartLinePosition.Character + 1;
            var change = ParseOperation(
                methodName,
                invocation,
                sourceFile,
                sourceLine,
                sourceColumn);

            if (change is not null)
                changes.Add(change);
        }

        return new MigrationAnalysisResult(changes, unsupported);
    }

    private static SchemaChange? ParseOperation(
        string methodName,
        InvocationExpressionSyntax invocation,
        string? sourceFile,
        int sourceLine,
        int sourceColumn)
    {
        var name = GetStringArgument(invocation, "name");
        var table = GetStringArgument(invocation, "table");
        var newName = GetStringArgument(invocation, "newName");

        switch (methodName)
        {
            case "DropColumn":
                if (name is null || table is null)
                    return null;

                return Create(
                    SchemaObjectType.Column,
                    SchemaOperation.Drop,
                    name,
                    table,
                    oldValue: null,
                    newValue: null,
                    destructive: true,
                    sourceFile,
                    sourceLine,
                    sourceColumn);

            case "AddColumn":
                if (name is null || table is null)
                    return null;

                return Create(
                    SchemaObjectType.Column,
                    SchemaOperation.Add,
                    name,
                    table,
                    oldValue: null,
                    newValue: GetGenericType(invocation),
                    destructive: false,
                    sourceFile,
                    sourceLine,
                    sourceColumn);

            case "AlterColumn":
                if (name is null || table is null)
                    return null;

                return Create(
                    SchemaObjectType.Column,
                    SchemaOperation.Alter,
                    name,
                    table,
                    oldValue: GetNamedTypeArgument(invocation, "oldClrType"),
                    newValue: GetGenericType(invocation),
                    destructive: true,
                    sourceFile,
                    sourceLine,
                    sourceColumn);

            case "RenameColumn":
                if (name is null || table is null || newName is null)
                    return null;

                return Create(
                    SchemaObjectType.Column,
                    SchemaOperation.Rename,
                    name,
                    table,
                    oldValue: name,
                    newValue: newName,
                    destructive: true,
                    sourceFile,
                    sourceLine,
                    sourceColumn);

            case "CreateTable":
                if (name is null)
                    return null;

                return Create(
                    SchemaObjectType.Table,
                    SchemaOperation.Add,
                    name,
                    null,
                    null,
                    name,
                    destructive: false,
                    sourceFile,
                    sourceLine,
                    sourceColumn);

            case "DropTable":
                if (name is null)
                    return null;

                return Create(
                    SchemaObjectType.Table,
                    SchemaOperation.Drop,
                    name,
                    null,
                    name,
                    null,
                    destructive: true,
                    sourceFile,
                    sourceLine,
                    sourceColumn);

            case "RenameTable":
                if (name is null || newName is null)
                    return null;

                return Create(
                    SchemaObjectType.Table,
                    SchemaOperation.Rename,
                    name,
                    null,
                    name,
                    newName,
                    destructive: true,
                    sourceFile,
                    sourceLine,
                    sourceColumn);

            case "CreateIndex":
                if (name is null || table is null)
                    return null;

                return Create(
                    SchemaObjectType.Index,
                    SchemaOperation.Add,
                    name,
                    table,
                    null,
                    name,
                    destructive: false,
                    sourceFile,
                    sourceLine,
                    sourceColumn);

            case "DropIndex":
                if (name is null || table is null)
                    return null;

                return Create(
                    SchemaObjectType.Index,
                    SchemaOperation.Drop,
                    name,
                    table,
                    name,
                    null,
                    destructive: false,
                    sourceFile,
                    sourceLine,
                    sourceColumn);

            case "AddPrimaryKey":
            case "AddForeignKey":
                if (name is null || table is null)
                    return null;

                return Create(
                    SchemaObjectType.Constraint,
                    SchemaOperation.Add,
                    name,
                    table,
                    null,
                    name,
                    destructive: false,
                    sourceFile,
                    sourceLine,
                    sourceColumn);

            case "DropPrimaryKey":
            case "DropForeignKey":
                if (name is null || table is null)
                    return null;

                return Create(
                    SchemaObjectType.Constraint,
                    SchemaOperation.Drop,
                    name,
                    table,
                    name,
                    null,
                    destructive: true,
                    sourceFile,
                    sourceLine,
                    sourceColumn);

            default:
                return null;
        }
    }

    private static SchemaChange Create(
        SchemaObjectType objectType,
        SchemaOperation operation,
        string objectName,
        string? parentObjectName,
        string? oldValue,
        string? newValue,
        bool destructive,
        string? sourceFile,
        int sourceLine,
        int sourceColumn)
    {
        return new SchemaChange(
            objectType,
            operation,
            objectName,
            parentObjectName,
            oldValue,
            newValue,
            destructive,
            sourceFile,
            sourceLine,
            sourceColumn);
    }

    private static string? GetStringArgument(
        InvocationExpressionSyntax invocation,
        string argumentName)
    {
        var argument = invocation.ArgumentList.Arguments
            .FirstOrDefault(a =>
                a.NameColon?.Name.Identifier.ValueText == argumentName);

        if (argument is null &&
            invocation.ArgumentList.Arguments.All(a => a.NameColon is null))
        {
            var arguments = invocation.ArgumentList.Arguments;
            var positionalIndex = argumentName switch
            {
                "name" => 0,
                "table" => 1,
                "newName" => arguments.Count == 2 ? 1 : 2,
                _ => -1
            };

            if (positionalIndex >= 0 && arguments.Count > positionalIndex)
                argument = arguments[positionalIndex];
        }

        if (argument?.Expression is LiteralExpressionSyntax literal &&
            literal.IsKind(SyntaxKind.StringLiteralExpression))
        {
            return literal.Token.ValueText;
        }

        return null;
    }

    private static string? GetGenericType(
        InvocationExpressionSyntax invocation)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax member ||
            member.Name is not GenericNameSyntax generic ||
            generic.TypeArgumentList.Arguments.Count == 0)
        {
            return null;
        }

        return generic.TypeArgumentList.Arguments[0].ToString();
    }

    private static string? GetNamedTypeArgument(
        InvocationExpressionSyntax invocation,
        string argumentName)
    {
        var argument = invocation.ArgumentList.Arguments
            .FirstOrDefault(a =>
                a.NameColon?.Name.Identifier.ValueText == argumentName);

        return argument?.Expression.ToString();
    }
}
