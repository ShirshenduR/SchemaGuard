using SchemaGuard.Application.Analysis;
using SchemaGuard.Domain.Enums;
using SchemaGuard.Infrastructure.Analysis;

namespace SchemaGuard.UnitTests;

public class AnalysisRepositoryTenantTests
{
    [Fact]
    public async Task InMemoryRepository_ShouldIsolateResultsByOrganization()
    {
        var repository = new InMemoryAnalysisRepository();
        var result = new AnalysisResult(
            [],
            [],
            [],
            0,
            RiskLevel.None);

        var analysisId = await repository.SaveAsync(result, "org-a");

        Assert.NotNull(await repository.GetAsync(analysisId, "org-a"));
        Assert.Null(await repository.GetAsync(analysisId, "org-b"));

        var orgAHistory = await repository.ListAsync("org-a");
        var orgBHistory = await repository.ListAsync("org-b");
        Assert.Single(orgAHistory);
        Assert.Empty(orgBHistory);
    }
}
