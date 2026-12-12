using SchemaGuard.Domain.Changes;

namespace SchemaGuard.Analysis.MigrationAnalyzer;

public sealed record MigrationAnalysisResult(
    IReadOnlyList<SchemaChange> Changes,
    IReadOnlyList<string> UnsupportedOperations
);