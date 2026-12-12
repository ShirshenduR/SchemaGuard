namespace SchemaGuard.Analysis.CodeAnalysis;

public sealed record CodeDependency(
    string Symbol,
    string Kind,
    string File,
    int Line,
    int Column,
    string? DatabaseObject = null
);
