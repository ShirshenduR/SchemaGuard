namespace SchemaGuard.Domain.Models;

public sealed record TableSchema(
    string Name,
    IReadOnlyList<ColumnSchema> Columns
);