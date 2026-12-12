using SchemaGuard.Application.Analysis;
using SchemaGuard.Analysis.CodeAnalysis;
using SchemaGuard.Analysis.MigrationAnalyzer;
using SchemaGuard.Analysis.Risk;
using SchemaGuard.Domain.Changes;
using Microsoft.Extensions.Configuration;

namespace SchemaGuard.Infrastructure.Analysis;

public sealed class AnalysisService : IAnalysisService
{
    private readonly string? _allowedRoot;
    private readonly IReadOnlyDictionary<string, string> _organizationRoots =
        new Dictionary<string, string>(StringComparer.Ordinal);

    public AnalysisService()
    {
    }

    public AnalysisService(IConfiguration configuration)
    {
        _allowedRoot = configuration["Analysis:AllowedRoot"];
        _organizationRoots = configuration
            .GetSection("Analysis:Organizations")
            .GetChildren()
            .Select(section => new
            {
                OrganizationId = section["OrganizationId"],
                Root = section["Root"]
            })
            .Where(item =>
                !string.IsNullOrWhiteSpace(item.OrganizationId) &&
                !string.IsNullOrWhiteSpace(item.Root))
            .ToDictionary(
                item => item.OrganizationId!,
                item => item.Root!,
                StringComparer.Ordinal);
    }

    public async Task<AnalysisResult> AnalyzeAsync(
        AnalysisRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.RiskThreshold is < 0 or > 100)
            throw new ArgumentOutOfRangeException(
                nameof(request),
                "Risk threshold must be between 0 and 100.");

        var migrationDirectory = ResolveDirectory(
            request.MigrationDirectory,
            request.OrganizationId);
        var sourceDirectory = ResolveDirectory(
            request.SourceDirectory,
            request.OrganizationId);

        if (migrationDirectory is null)
            throw new DirectoryNotFoundException(
                $"Migration directory not found: {request.MigrationDirectory}");
        if (sourceDirectory is null)
            throw new DirectoryNotFoundException(
                $"Source directory not found: {request.SourceDirectory}");

        var changes = new List<SchemaChange>();
        var unsupported = new List<string>();
        var analyzer = new EfMigrationAnalyzer();

        var enumerationOptions = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            AttributesToSkip = FileAttributes.ReparsePoint |
                               FileAttributes.Hidden |
                               FileAttributes.System,
            IgnoreInaccessible = false
        };
        var migrationFiles = Directory.EnumerateFiles(
                migrationDirectory,
                "*.cs",
                enumerationOptions)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .OrderBy(file => file, StringComparer.Ordinal);

        foreach (var file in migrationFiles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var migration = await File.ReadAllTextAsync(file, cancellationToken);
            var result = analyzer.Analyze(migration, file);
            changes.AddRange(result.Changes);
            unsupported.AddRange(result.UnsupportedOperations.Select(
                message => $"{file}: {message}"));
        }

        var riskReport = new MigrationRiskEngine().Evaluate(changes);
        var dependencyReport = new CSharpCodeDependencyAnalyzer()
            .Analyze(sourceDirectory, changes);

        var dependencies = dependencyReport.Dependencies
            .Select(dependency => new AnalysisDependency(
                dependency.Symbol,
                dependency.Kind,
                dependency.File,
                dependency.Line,
                dependency.Column,
                dependency.DatabaseObject))
            .ToList();

        return new AnalysisResult(
            riskReport.Findings,
            dependencies,
            unsupported,
            riskReport.OverallScore,
            riskReport.OverallLevel,
            request.RiskThreshold,
            riskReport.OverallScore >= request.RiskThreshold);
    }

    private string? ResolveDirectory(string path, string? organizationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var root = _allowedRoot;
        if (!string.IsNullOrWhiteSpace(organizationId))
        {
            if (_organizationRoots.TryGetValue(organizationId, out var organizationRoot))
            {
                root = organizationRoot;
            }
            else if (!string.IsNullOrWhiteSpace(_allowedRoot))
            {
                throw new UnauthorizedAccessException(
                    "No analysis workspace is configured for this organization.");
            }
        }

        if (!string.IsNullOrWhiteSpace(root))
        {
            var allowedRoot = Path.GetFullPath(_allowedRoot ?? root);
            var organizationWorkspace = Path.GetFullPath(root);
            if (!IsWithinRoot(organizationWorkspace, allowedRoot))
                throw new UnauthorizedAccessException(
                    "Organization workspace is outside the configured analysis root.");

            var candidate = Path.GetFullPath(
                path,
                Path.IsPathRooted(path)
                    ? Path.GetPathRoot(path)!
                    : organizationWorkspace);

            if (!IsWithinRoot(candidate, organizationWorkspace))
                throw new UnauthorizedAccessException(
                    "Requested analysis directory is outside this organization's workspace.");
            if (!Directory.Exists(candidate))
                return null;
            if (ContainsReparsePoint(candidate, organizationWorkspace))
                throw new UnauthorizedAccessException(
                    "Analysis directories cannot traverse symbolic links.");

            return candidate;
        }

        if (Path.IsPathRooted(path))
            return Directory.Exists(path) ? Path.GetFullPath(path) : null;

        var candidates = new HashSet<string>(StringComparer.Ordinal);
        var currentDirectory = new DirectoryInfo(
            Directory.GetCurrentDirectory());

        for (var directory = currentDirectory; directory is not null; directory = directory.Parent)
        {
            candidates.Add(Path.GetFullPath(
                Path.Combine(directory.FullName, path)));
        }

        return candidates
            .Select(candidate => new DirectoryInfo(candidate))
            .FirstOrDefault(directory => directory.Exists)
            ?.FullName;
    }

    private static bool IsWithinRoot(string candidate, string root)
    {
        var relativePath = Path.GetRelativePath(root, candidate);
        return relativePath == "." ||
               (!Path.IsPathRooted(relativePath) &&
                relativePath != ".." &&
                !relativePath.StartsWith(
                    $"..{Path.DirectorySeparatorChar}",
                    StringComparison.Ordinal));
    }

    private static bool ContainsReparsePoint(string candidate, string root)
    {
        var relativePath = Path.GetRelativePath(root, candidate);
        var current = root;
        if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
            return true;

        if (relativePath == ".")
            return false;

        foreach (var segment in relativePath.Split(
                     Path.DirectorySeparatorChar,
                     StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, segment);
            if (Directory.Exists(current) &&
                (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
            {
                return true;
            }
        }

        return false;
    }
}
