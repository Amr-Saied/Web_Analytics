namespace WebAnalytics.Shared.DTOs;

public class AnalyticsDataDto
{
    public string Page { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public int Users { get; set; }
    public int Sessions { get; set; }
    public int Views { get; set; }
    public decimal PerformanceScore { get; set; }
    public int LCP_ms { get; set; }
}
