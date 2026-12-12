using System.Text.Json;
using SchemaGuard.Application.Analysis;
using SchemaGuard.Infrastructure.Analysis;

if (args.Length == 0)
{
    PrintUsage();
    return 2;
}

if (args[0] is "help" or "--help" or "-h")
{
    PrintUsage();
    return 0;
}

if (!string.Equals(args[0], "analyze", StringComparison.OrdinalIgnoreCase))
{
    Console.Error.WriteLine($"Unknown command: {args[0]}");
    PrintUsage();
    return 2;
}

string migrations = ".";
string source = ".";
string format = "human";
var threshold = 50;

for (var i = 1; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--migrations":
            migrations = GetValue(args, ref i, "--migrations");
            break;
        case "--source":
            source = GetValue(args, ref i, "--source");
            break;
        case "--format":
            format = GetValue(args, ref i, "--format");
            break;
        case "--threshold":
            if (!int.TryParse(GetValue(args, ref i, "--threshold"), out threshold) ||
                threshold is < 0 or > 100)
            {
                Console.Error.WriteLine("--threshold must be an integer from 0 to 100.");
                return 2;
            }
            break;
        default:
            Console.Error.WriteLine($"Unknown argument: {args[i]}");
            return 2;
    }
}

try
{
    IAnalysisService service = new AnalysisService();
    var result = await service.AnalyzeAsync(new AnalysisRequest(
        Path.GetFullPath(migrations),
        Path.GetFullPath(source),
        threshold,
        format));

    if (string.Equals(format, "json", StringComparison.OrdinalIgnoreCase))
    {
        Console.WriteLine(JsonSerializer.Serialize(result, new JsonSerializerOptions
        {
            WriteIndented = true
        }));
    }
    else
    {
        Console.WriteLine($"SchemaGuard risk: {result.OverallLevel} ({result.OverallScore}/100)");
        foreach (var finding in result.Findings)
        {
            var location = finding.SourceFile is null
                ? finding.DatabaseObject ?? finding.RuleId
                : $"{finding.SourceFile}:{finding.SourceLine}:{finding.SourceColumn}";
            Console.WriteLine($"- [{finding.Level}] {finding.Title}");
            Console.WriteLine($"  {finding.Message}");
            Console.WriteLine($"  Location: {location}");
            Console.WriteLine($"  Recommendation: {finding.Recommendation}");
        }

        foreach (var dependency in result.Dependencies)
            Console.WriteLine(
                $"Dependency: {dependency.Symbol} ({dependency.Kind}) at {dependency.File}:{dependency.Line}");

        foreach (var message in result.UnsupportedOperations)
            Console.WriteLine($"Unsupported: {message}");
    }

    return result.OverallScore >= threshold ? 1 : 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine($"SchemaGuard error: {exception.Message}");
    return 2;
}

static string GetValue(string[] args, ref int index, string option)
{
    if (index + 1 >= args.Length)
        throw new ArgumentException($"Missing value for {option}.");
    return args[++index];
}

static void PrintUsage()
{
    Console.WriteLine(
        "Usage: schemaguard analyze --migrations <directory> --source <directory> [--format json|human] [--threshold 0-100]");
}
