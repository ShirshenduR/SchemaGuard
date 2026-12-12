namespace SchemaGuard.Domain.Models;

public sealed record SchemaSnapshot(
    string Provider,
    IReadOnlyList<TableSchema> Tables
);