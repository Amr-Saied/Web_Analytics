using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Serilog;
using WebAnalytics.Shared.Data;
using WebAnalytics.Shared.DTOs;

namespace WebAnalytics.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class ReportsController : ControllerBase
{
    private readonly WebAnalyticsDbContext _context;

    public ReportsController(WebAnalyticsDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Get overview report with totals across all pages and dates
    /// </summary>
    [HttpGet("overview")]
    [ProducesResponseType(typeof(OverviewReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetOverview()
    {
        try
        {
            // Aggregate totals from DailyStats
            var dailyStats = await _context.DailyStats.ToListAsync();

            if (!dailyStats.Any())
            {
                return Ok(
                    new OverviewReportDto
                    {
                        TotalUsers = 0,
                        TotalSessions = 0,
                        TotalViews = 0,
                        AvgPerformance = 0
                    }
                );
            }

            var report = new OverviewReportDto
            {
                TotalUsers = dailyStats.Sum(ds => ds.TotalUsers),
                TotalSessions = dailyStats.Sum(ds => ds.TotalSessions),
                TotalViews = dailyStats.Sum(ds => ds.TotalViews),
                AvgPerformance = dailyStats.Average(ds => ds.AvgPerformance)
            };

            Log.Information(
                "Overview report generated: Users={Users}, Sessions={Sessions}, Views={Views}",
                report.TotalUsers,
                report.TotalSessions,
                report.TotalViews
            );

            return Ok(report);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error generating overview report");
            return StatusCode(500, new { error = "Internal server error", message = ex.Message });
        }
    }

    /// <summary>
    /// Get per-page report with aggregated statistics grouped by page
    /// </summary>
    [HttpGet("pages")]
    [ProducesResponseType(typeof(List<PageReportDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetPageReports()
    {
        try
        {
            // Aggregate by page from RawData
            var pageReports = await _context
                .RawData.GroupBy(r => r.Page)
                .Select(g => new PageReportDto
                {
                    Page = g.Key,
                    TotalUsers = g.Sum(r => r.Users),
                    TotalSessions = g.Sum(r => r.Sessions),
                    TotalViews = g.Sum(r => r.Views),
                    AvgPerformance = g.Average(r => r.PerformanceScore)
                })
                .OrderByDescending(p => p.TotalUsers)
                .ToListAsync();

            Log.Information("Page reports generated: {PageCount} pages", pageReports.Count);

            return Ok(pageReports);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error generating page reports");
            return StatusCode(500, new { error = "Internal server error", message = ex.Message });
        }
    }
}
