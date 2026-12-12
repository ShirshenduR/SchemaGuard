using SchemaGuard.Domain.Changes;
using SchemaGuard.Domain.Enums;
using SchemaGuard.Domain.Models;

namespace SchemaGuard.Analysis.SchemaDiffer;

public sealed class SchemaDiffEngine
{
    public IReadOnlyList<SchemaChange> Compare(
        SchemaSnapshot oldSchema,
        SchemaSnapshot newSchema)
    {
        ArgumentNullException.ThrowIfNull(oldSchema);
        ArgumentNullException.ThrowIfNull(newSchema);

        var changes = new List<SchemaChange>();

        CompareTables(oldSchema, newSchema, changes);

        return changes;
    }

    private static void CompareTables(
        SchemaSnapshot oldSchema,
        SchemaSnapshot newSchema,
        List<SchemaChange> changes)
    {
        var oldTables = oldSchema.Tables
            .Where(t => !string.IsNullOrWhiteSpace(t.Name))
            .GroupBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var newTables = newSchema.Tables
            .Where(t => !string.IsNullOrWhiteSpace(t.Name))
            .GroupBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        // Detect removed tables
        foreach (var oldTable in oldTables.Values)
        {
            if (!newTables.ContainsKey(oldTable.Name))
            {
                changes.Add(new SchemaChange(
                    SchemaObjectType.Table,
                    SchemaOperation.Drop,
                    oldTable.Name,
                    null,
                    oldTable.Name,
                    null,
                    true
                ));
            }
        }

        // Detect added tables
        foreach (var newTable in newTables.Values)
        {
            if (!oldTables.ContainsKey(newTable.Name))
            {
                changes.Add(new SchemaChange(
                    SchemaObjectType.Table,
                    SchemaOperation.Add,
                    newTable.Name,
                    null,
                    null,
                    newTable.Name,
                    false
                ));
            }
        }

        // Compare columns in tables that still exist
        foreach (var oldTable in oldTables.Values)
        {
            if (newTables.TryGetValue(oldTable.Name, out var newTable))
            {
                CompareColumns(oldTable, newTable, changes);
            }
        }
    }

    private static void CompareColumns(
        TableSchema oldTable,
        TableSchema newTable,
        List<SchemaChange> changes)
    {
        var oldColumns = oldTable.Columns
            .Where(c => !string.IsNullOrWhiteSpace(c.Name))
            .GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var newColumns = newTable.Columns
            .Where(c => !string.IsNullOrWhiteSpace(c.Name))
            .GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        // Detect removed columns
        foreach (var oldColumn in oldColumns.Values)
        {
            if (!newColumns.ContainsKey(oldColumn.Name))
            {
                changes.Add(new SchemaChange(
                    SchemaObjectType.Column,
                    SchemaOperation.Drop,
                    oldColumn.Name,
                    oldTable.Name,
                    oldColumn.DataType,
                    null,
                    true
                ));
            }
        }

        // Detect added and modified columns
        foreach (var newColumn in newColumns.Values)
        {
            if (!oldColumns.TryGetValue(newColumn.Name, out var oldColumn))
            {
                changes.Add(new SchemaChange(
                    SchemaObjectType.Column,
                    SchemaOperation.Add,
                    newColumn.Name,
                    newTable.Name,
                    null,
                    newColumn.DataType,
                    false
                ));

                continue;
            }

            if (!string.Equals(
                oldColumn.DataType,
                newColumn.DataType,
                StringComparison.OrdinalIgnoreCase))
            {
                changes.Add(new SchemaChange(
                    SchemaObjectType.Column,
                    SchemaOperation.Alter,
                    newColumn.Name,
                    newTable.Name,
                    oldColumn.DataType,
                    newColumn.DataType,
                    true
                ));
            }

            if (oldColumn.IsNullable != newColumn.IsNullable)
            {
                changes.Add(new SchemaChange(
                    SchemaObjectType.Column,
                    SchemaOperation.Alter,
                    newColumn.Name,
                    newTable.Name,
                    oldColumn.IsNullable ? "NULL" : "NOT NULL",
                    newColumn.IsNullable ? "NULL" : "NOT NULL",
                    !newColumn.IsNullable
                ));
            }

            if (oldColumn.IsPrimaryKey != newColumn.IsPrimaryKey)
            {
                changes.Add(new SchemaChange(
                    SchemaObjectType.Column,
                    SchemaOperation.Alter,
                    newColumn.Name,
                    newTable.Name,
                    oldColumn.IsPrimaryKey ? "PRIMARY KEY" : "NOT PRIMARY KEY",
                    newColumn.IsPrimaryKey ? "PRIMARY KEY" : "NOT PRIMARY KEY",
                    true
                ));
            }

            if (!string.Equals(
                oldColumn.DefaultValue,
                newColumn.DefaultValue,
                StringComparison.Ordinal))
            {
                changes.Add(new SchemaChange(
                    SchemaObjectType.Column,
                    SchemaOperation.Alter,
                    newColumn.Name,
                    newTable.Name,
                    oldColumn.DefaultValue,
                    newColumn.DefaultValue,
                    false
                ));
            }
        }
    }
}