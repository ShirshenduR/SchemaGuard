using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SchemaGuard.Domain.Changes;
using SchemaGuard.Domain.Enums;

namespace SchemaGuard.Analysis.CodeAnalysis;

public sealed class CSharpCodeDependencyAnalyzer
{
    public CodeDependencyReport Analyze(string sourceDirectory)
        => Analyze(sourceDirectory, []);

    public CodeDependencyReport Analyze(
        string sourceDirectory,
        IReadOnlyList<SchemaChange> changes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceDirectory);
        if (!Directory.Exists(sourceDirectory))
            throw new DirectoryNotFoundException($"Source directory not found: {sourceDirectory}");

        var names = BuildDatabaseObjectNames(changes);
        var dependencies = new List<CodeDependency>();

        var enumerationOptions = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            AttributesToSkip = FileAttributes.ReparsePoint |
                               FileAttributes.Hidden |
                               FileAttributes.System,
            IgnoreInaccessible = false
        };
        foreach (var file in Directory.EnumerateFiles(
                     sourceDirectory,
                     "*.cs",
                     enumerationOptions)
                 .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
                 .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
                 .OrderBy(file => file, StringComparer.Ordinal))
        {
            var code = File.ReadAllText(file);
            var tree = CSharpSyntaxTree.ParseText(code, path: file);
            var root = tree.GetRoot();

            foreach (var property in root.DescendantNodes().OfType<PropertyDeclarationSyntax>())
            {
                var symbol = property.Identifier.ValueText;
                if (names.Count > 0 && !IsRelevant(symbol, names))
                    continue;

                var position = tree.GetLineSpan(property.Span).StartLinePosition;
                dependencies.Add(new CodeDependency(
                    property.Identifier.ValueText,
                    property.Parent is ClassDeclarationSyntax cls
                        ? $"Property ({cls.Identifier.ValueText})"
                        : "Property",
                    file,
                    position.Line + 1,
                    position.Character + 1,
                    FindDatabaseObject(property.Identifier.ValueText, names)));
            }

            foreach (var identifier in root.DescendantNodes().OfType<IdentifierNameSyntax>())
            {
                var symbol = identifier.Identifier.ValueText;
                if (names.Count == 0)
                    continue;
                if (!IsRelevant(symbol, names))
                    continue;

                var position = tree.GetLineSpan(identifier.Span).StartLinePosition;
                if (root.FindToken(identifier.SpanStart).Parent is PropertyDeclarationSyntax)
                    continue;

                var kind = GetUsageKind(identifier);
                dependencies.Add(new CodeDependency(
                    symbol,
                    kind,
                    file,
                    position.Line + 1,
                    position.Character + 1,
                    FindDatabaseObject(symbol, names)));
            }
        }

        return new CodeDependencyReport(
            dependencies
                .GroupBy(d => (d.Symbol, d.Kind, d.File, d.Line, d.Column, d.DatabaseObject))
                .Select(g => g.First())
                .OrderBy(d => d.File, StringComparer.Ordinal)
                .ThenBy(d => d.Line)
                .ThenBy(d => d.Column)
                .ToList());
    }

    private static HashSet<string> BuildDatabaseObjectNames(IReadOnlyList<SchemaChange> changes)
    {
        return changes
            .SelectMany(change => new[]
            {
                change.ObjectName,
                change.NewValue,
                change.OldValue
            })
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsRelevant(string symbol, IReadOnlySet<string> names)
    {
        if (names.Contains(symbol))
            return true;

        return names.Any(name =>
            symbol.Contains(name, StringComparison.OrdinalIgnoreCase) ||
            name.Contains(symbol, StringComparison.OrdinalIgnoreCase));
    }

    private static string? FindDatabaseObject(string symbol, IReadOnlySet<string> names)
    {
        return names.FirstOrDefault(name =>
            string.Equals(name, symbol, StringComparison.OrdinalIgnoreCase) ||
            symbol.Contains(name, StringComparison.OrdinalIgnoreCase) ||
            name.Contains(symbol, StringComparison.OrdinalIgnoreCase));
    }

    private static string GetUsageKind(IdentifierNameSyntax identifier)
    {
        if (identifier.Ancestors().OfType<MethodDeclarationSyntax>().Any())
            return "Method reference";
        if (identifier.Ancestors().OfType<ClassDeclarationSyntax>().Any())
            return "Class reference";
        return "Identifier reference";
    }
}
