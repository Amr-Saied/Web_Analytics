namespace WebAnalytics.Shared.DTOs;

/// <summary>
/// Per-page report with aggregated statistics
/// </summary>
public class PageReportDto
{
    public string Page { get; set; } = string.Empty;
    public int TotalUsers { get; set; }
    public int TotalSessions { get; set; }
    public int TotalViews { get; set; }
    public decimal AvgPerformance { get; set; }
}
