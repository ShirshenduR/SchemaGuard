using SchemaGuard.Domain.Enums;

namespace SchemaGuard.Domain.Changes;

public sealed record SchemaChange(
    SchemaObjectType ObjectType,
    SchemaOperation Operation,
    string ObjectName,
    string? ParentObjectName,
    string? OldValue,
    string? NewValue,
    bool IsDestructive,
    string? SourceFile = null,
    int? SourceLine = null,
    int? SourceColumn = null
);