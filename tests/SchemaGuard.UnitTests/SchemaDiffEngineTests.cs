using SchemaGuard.Analysis.SchemaDiffer;
using SchemaGuard.Domain.Changes;
using SchemaGuard.Domain.Enums;
using SchemaGuard.Domain.Models;

namespace SchemaGuard.UnitTests;

public class SchemaDiffEngineTests
{
    private readonly SchemaDiffEngine _engine = new();

    [Fact]
    public void Compare_ShouldDetectRemovedColumn()
    {
        // Arrange
        var oldSchema = new SchemaSnapshot(
            "PostgreSQL",
            [
                new TableSchema(
                    "Orders",
                    [
                        new ColumnSchema("Id", "uuid", false),
                        new ColumnSchema("CustomerEmail", "text", true)
                    ])
            ]);

        var newSchema = new SchemaSnapshot(
            "PostgreSQL",
            [
                new TableSchema(
                    "Orders",
                    [
                        new ColumnSchema("Id", "uuid", false)
                    ])
            ]);

        // Act
        var changes = _engine.Compare(oldSchema, newSchema);

        // Assert
        var removedColumn = Assert.Single(changes);

        Assert.Equal(SchemaObjectType.Column, removedColumn.ObjectType);
        Assert.Equal(SchemaOperation.Drop, removedColumn.Operation);
        Assert.Equal("CustomerEmail", removedColumn.ObjectName);
        Assert.Equal("Orders", removedColumn.ParentObjectName);
        Assert.True(removedColumn.IsDestructive);
    }

    [Fact]
    public void Compare_ShouldDetectAddedColumn()
    {
        var oldSchema = new SchemaSnapshot(
            "PostgreSQL",
            [
                new TableSchema(
                    "Orders",
                    [
                        new ColumnSchema("Id", "uuid", false)
                    ])
            ]);

        var newSchema = new SchemaSnapshot(
            "PostgreSQL",
            [
                new TableSchema(
                    "Orders",
                    [
                        new ColumnSchema("Id", "uuid", false),
                        new ColumnSchema("Status", "text", true)
                    ])
            ]);

        var changes = _engine.Compare(oldSchema, newSchema);

        var addedColumn = Assert.Single(changes);

        Assert.Equal(SchemaOperation.Add, addedColumn.Operation);
        Assert.Equal("Status", addedColumn.ObjectName);
        Assert.False(addedColumn.IsDestructive);
    }

    [Fact]
    public void Compare_ShouldDetectModifiedColumnType()
    {
        var oldSchema = new SchemaSnapshot(
            "PostgreSQL",
            [
                new TableSchema(
                    "Orders",
                    [
                        new ColumnSchema("Id", "integer", false)
                    ])
            ]);

        var newSchema = new SchemaSnapshot(
            "PostgreSQL",
            [
                new TableSchema(
                    "Orders",
                    [
                        new ColumnSchema("Id", "bigint", false)
                    ])
            ]);

        var changes = _engine.Compare(oldSchema, newSchema);

        var alteredColumn = Assert.Single(changes);

        Assert.Equal(SchemaOperation.Alter, alteredColumn.Operation);
        Assert.Equal("integer", alteredColumn.OldValue);
        Assert.Equal("bigint", alteredColumn.NewValue);
    }
}