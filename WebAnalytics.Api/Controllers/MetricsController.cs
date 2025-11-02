using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Serilog;
using WebAnalytics.Api.Services;
using WebAnalytics.Shared.DTOs;

namespace WebAnalytics.Api.Controllers;

/// <summary>
/// Controller for exposing metrics in JSON format for frontend consumption
/// </summary>
[Authorize]
[ApiController]
[Route("api/[controller]")]
public class MetricsController : ControllerBase
{
    private readonly MetricsService _metricsService;

    public MetricsController(MetricsService metricsService)
    {
        _metricsService = metricsService;
    }

    /// <summary>
    /// Get metrics summary in JSON format for frontend dashboards
    /// Returns messages published/consumed/failed counts and performance statistics (DB operations, message processing durations)
    /// </summary>
    /// <returns>Metrics summary with message counts and performance stats</returns>
    [HttpGet]
    [ProducesResponseType(typeof(MetricsSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public IActionResult GetMetrics()
    {
        try
        {
            var summary = _metricsService.GetMetricsSummary();
            Log.Debug("Metrics summary requested and returned successfully");
            return Ok(summary);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error retrieving metrics summary");
            return StatusCode(500, new { error = "Internal server error", message = ex.Message });
        }
    }
}
