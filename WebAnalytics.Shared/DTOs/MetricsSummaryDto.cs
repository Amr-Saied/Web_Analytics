namespace WebAnalytics.Shared.DTOs;

/// <summary>
/// Summary of system metrics in JSON format for frontend consumption
/// </summary>
public class MetricsSummaryDto
{
    public MessagesMetricsDto Messages { get; set; } = new();
    public PerformanceMetricsDto Performance { get; set; } = new();
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public class MessagesMetricsDto
{
    public PublishedMetricsDto Published { get; set; } = new();
    public long Consumed { get; set; }
    public FailedMetricsDto Failed { get; set; } = new();
}

public class PublishedMetricsDto
{
    public long Success { get; set; }
    public long Failed { get; set; }
    public long Total { get; set; }
}

public class FailedMetricsDto
{
    public long DbError { get; set; }
    public long JsonError { get; set; }
    public long MaxRetries { get; set; }
    public long Unexpected { get; set; }
    public long Total { get; set; }
}

public class PerformanceMetricsDto
{
    public DurationMetricsDto DbOperation { get; set; } = new();
    public DurationMetricsDto MessageProcessing { get; set; } = new();
}

public class DurationMetricsDto
{
    public double AvgMs { get; set; }
    public double P50Ms { get; set; }
    public double P95Ms { get; set; }
    public double P99Ms { get; set; }
    public long Count { get; set; }
}
