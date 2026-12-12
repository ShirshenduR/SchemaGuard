using SchemaGuard.Analysis.CodeAnalysis;
using SchemaGuard.Domain.Changes;
using SchemaGuard.Domain.Enums;

namespace SchemaGuard.UnitTests;

public class CSharpCodeDependencyAnalyzerTests
{
    [Fact]
    public void Analyze_ShouldFindPropertyAndServiceReferences()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"schemaguard-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);

        try
        {
            File.WriteAllText(
                Path.Combine(directory, "User.cs"),
                """
                public class User
                {
                    public string Email { get; set; } = "";
                }
                """);
            File.WriteAllText(
                Path.Combine(directory, "UserService.cs"),
                """
                public class UserService
                {
                    public bool UsesEmail(User user) => user.Email != null;
                }
                """);

            var changes = new[]
            {
                new SchemaChange(
                    SchemaObjectType.Column,
                    SchemaOperation.Drop,
                    "Email",
                    "Users",
                    "text",
                    null,
                    true)
            };

            var report = new CSharpCodeDependencyAnalyzer()
                .Analyze(directory, changes);

            Assert.Contains(report.Dependencies, d =>
                d.Symbol == "Email" &&
                d.File.EndsWith("User.cs", StringComparison.Ordinal));
            Assert.Contains(report.Dependencies, d =>
                d.Symbol == "Email" &&
                d.File.EndsWith("UserService.cs", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void Analyze_MissingDirectory_ShouldThrow()
    {
        var analyzer = new CSharpCodeDependencyAnalyzer();

        Assert.Throws<DirectoryNotFoundException>(() =>
            analyzer.Analyze(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))));
    }
}
