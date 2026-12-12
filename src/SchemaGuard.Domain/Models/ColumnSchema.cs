namespace SchemaGuard.Domain.Models;

public sealed record ColumnSchema(
    string Name,
    string DataType,
    bool IsNullable,
    bool IsPrimaryKey = false,
    string? DefaultValue = null
);