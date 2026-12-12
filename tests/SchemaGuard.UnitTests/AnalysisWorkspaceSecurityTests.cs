using Microsoft.Extensions.Configuration;
using SchemaGuard.Application.Analysis;
using SchemaGuard.Infrastructure.Analysis;

namespace SchemaGuard.UnitTests;

public class AnalysisWorkspaceSecurityTests
{
    [Fact]
    public async Task AnalyzeAsync_ShouldRejectPathsOutsideConfiguredRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), $"sg-root-{Guid.NewGuid():N}");
        var outside = Path.Combine(Path.GetTempPath(), $"sg-outside-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        Directory.CreateDirectory(outside);

        try
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Analysis:AllowedRoot"] = root
                })
                .Build();
            var service = new AnalysisService(configuration);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                service.AnalyzeAsync(new AnalysisRequest(
                    outside,
                    root,
                    50)));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
            Directory.Delete(outside, recursive: true);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_ShouldConfineOrganizationToItsWorkspace()
    {
        var root = Path.Combine(Path.GetTempPath(), $"sg-root-{Guid.NewGuid():N}");
        var orgA = Path.Combine(root, "org-a");
        var orgB = Path.Combine(root, "org-b");
        Directory.CreateDirectory(orgA);
        Directory.CreateDirectory(orgB);

        try
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Analysis:AllowedRoot"] = root,
                    ["Analysis:Organizations:0:OrganizationId"] = "tenant-a",
                    ["Analysis:Organizations:0:Root"] = orgA
                })
                .Build();
            var service = new AnalysisService(configuration);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                service.AnalyzeAsync(new AnalysisRequest(
                    "../org-b",
                    ".",
                    50,
                    OrganizationId: "tenant-a")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
