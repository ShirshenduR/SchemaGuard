using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using SchemaGuard.Application.Analysis;

namespace SchemaGuard.Api.Controllers;

[ApiController]
[Route("api/analysis")]
[Authorize(Policy = "ViewAnalysis")]
public sealed class AnalysisController : ControllerBase
{
    private readonly IAnalysisService _analysisService;
    private readonly IAnalysisRepository _repository;
    private readonly ILogger<AnalysisController> _logger;

    public AnalysisController(
        IAnalysisService analysisService,
        IAnalysisRepository repository,
        ILogger<AnalysisController> logger)
    {
        _analysisService = analysisService;
        _repository = repository;
        _logger = logger;
    }

    [HttpPost]
    [Authorize(Policy = "SubmitAnalysis")]
    [EnableRateLimiting("analysis")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AnalysisResponse>> Submit(
        [FromBody] AnalysisRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.MigrationDirectory) ||
            string.IsNullOrWhiteSpace(request.SourceDirectory))
        {
            return BadRequest("MigrationDirectory and SourceDirectory are required.");
        }

        if (request.RiskThreshold is < 0 or > 100)
        {
            return BadRequest("RiskThreshold must be between 0 and 100.");
        }

        try
        {
            var organizationId = User.FindFirst("organization")!.Value;
            var result = await _analysisService.AnalyzeAsync(
                request with { OrganizationId = organizationId },
                cancellationToken);
            var id = await _repository.SaveAsync(
                result,
                organizationId,
                cancellationToken);
            _logger.LogInformation(
                "Analysis {AnalysisId} completed with score {RiskScore}",
                id,
                result.OverallScore);

            return Accepted(
                $"/api/analysis/{id}",
                new AnalysisResponse(id, result));
        }
        catch (DirectoryNotFoundException exception)
        {
            return BadRequest(exception.Message);
        }
        catch (UnauthorizedAccessException exception)
        {
            return BadRequest(exception.Message);
        }
    }

    [HttpGet("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AnalysisResult>> Get(
        string id,
        CancellationToken cancellationToken)
    {
        var result = await _repository.GetAsync(
            id,
            User.FindFirst("organization")!.Value,
            cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }
}

public sealed record AnalysisResponse(string Id, AnalysisResult Result);
