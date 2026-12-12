namespace SchemaGuard.Analysis.CodeAnalysis;

public sealed record CodeDependencyReport(
    IReadOnlyList<CodeDependency> Dependencies
);
