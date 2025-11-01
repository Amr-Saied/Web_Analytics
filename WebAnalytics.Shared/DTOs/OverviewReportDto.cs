namespace WebAnalytics.Shared.DTOs;

/// <summary>
/// Overview report with totals across all pages and dates
/// </summary>
public class OverviewReportDto
{
    public int TotalUsers { get; set; }
    public int TotalSessions { get; set; }
    public int TotalViews { get; set; }
    public decimal AvgPerformance { get; set; }
}
