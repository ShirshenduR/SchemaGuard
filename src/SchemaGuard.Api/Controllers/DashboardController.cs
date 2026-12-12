using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SchemaGuard.Api.Auth;
using SchemaGuard.Api.Models;
using SchemaGuard.Application.Analysis;

namespace SchemaGuard.Api.Controllers;

[Authorize(Policy = "ViewAnalysis")]
public sealed class DashboardController : Controller
{
    private readonly IAnalysisService _analysisService;
    private readonly IAnalysisRepository _repository;

    public DashboardController(
        IAnalysisService analysisService,
        IAnalysisRepository repository)
    {
        _analysisService = analysisService;
        _repository = repository;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        CancellationToken cancellationToken)
    {
        var history = await _repository.ListAsync(
            User.FindFirst("organization")!.Value,
            50,
            cancellationToken);

        return View(new DashboardViewModel(
            history,
            new AnalysisForm(),
            null,
            null));
    }

    [HttpPost]
    [Authorize(Policy = "SubmitAnalysis")]
    [EnableRateLimiting("analysis")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Analyze(
        AnalysisForm form,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid ||
            string.IsNullOrWhiteSpace(form.MigrationDirectory) ||
            string.IsNullOrWhiteSpace(form.SourceDirectory))
        {
            var history = await _repository.ListAsync(
                User.FindFirst("organization")!.Value,
                50,
                cancellationToken);
            return View("Index", new DashboardViewModel(
                history,
                form,
                null,
                "Migration directory and source directory are required."));
        }

        if (form.RiskThreshold is < 0 or > 100)
        {
            var history = await _repository.ListAsync(
                User.FindFirst("organization")!.Value,
                50,
                cancellationToken);
            return View("Index", new DashboardViewModel(
                history,
                form,
                null,
                "Risk threshold must be between 0 and 100."));
        }

        try
        {
            var result = await _analysisService.AnalyzeAsync(
                new AnalysisRequest(
                    form.MigrationDirectory,
                    form.SourceDirectory,
                    form.RiskThreshold,
                    "human",
                    User.FindFirst("organization")!.Value),
                cancellationToken);
            await _repository.SaveAsync(
                result,
                User.FindFirst("organization")!.Value,
                cancellationToken);
            var history = await _repository.ListAsync(
                User.FindFirst("organization")!.Value,
                50,
                cancellationToken);

            return View("Index", new DashboardViewModel(
                history,
                form,
                result,
                null));
        }
        catch (Exception exception) when (
            exception is DirectoryNotFoundException or
            ArgumentException or
            UnauthorizedAccessException)
        {
            var history = await _repository.ListAsync(
                User.FindFirst("organization")!.Value,
                50,
                cancellationToken);
            return View("Index", new DashboardViewModel(
                history,
                form,
                null,
                exception.Message));
        }
    }

    [HttpGet("analysis/{id}")]
    public async Task<IActionResult> Details(
        string id,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(id))
            return NotFound();

        var result = await _repository.GetAsync(
            id,
            User.FindFirst("organization")!.Value,
            cancellationToken);
        return result is null
            ? NotFound()
            : View(new AnalysisDetailsViewModel(id, result));
    }

    [HttpGet("users")]
    [Authorize(Policy = "ManageUsers")]
    public IActionResult Users()
        => View(User.FindFirst("organization")!.Value);
}
