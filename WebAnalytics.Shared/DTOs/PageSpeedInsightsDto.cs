namespace WebAnalytics.Shared.DTOs;

public class PageSpeedInsightsDto
{
    public DateTime Date { get; set; }
    public string Page { get; set; } = string.Empty;
    public decimal PerformanceScore { get; set; }
    public int LCP_ms { get; set; }
}
