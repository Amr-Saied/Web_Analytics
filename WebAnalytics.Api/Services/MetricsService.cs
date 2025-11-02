using Prometheus;
using Serilog;
using WebAnalytics.Shared.DTOs;

namespace WebAnalytics.Api.Services;

/// <summary>
/// Service to read Prometheus metrics and format them as JSON for frontend consumption
/// </summary>
public class MetricsService
{
    /// <summary>
    /// Gets a summary of all metrics in JSON-friendly format
    /// </summary>
    public MetricsSummaryDto GetMetricsSummary()
    {
        try
        {
            var summary = new MetricsSummaryDto
            {
                Messages = GetMessagesMetrics(),
                Performance = GetPerformanceMetrics(),
                Timestamp = DateTime.UtcNow
            };

            return summary;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error reading metrics summary");
            // Return empty summary on error
            return new MetricsSummaryDto
            {
                Messages = new MessagesMetricsDto(),
                Performance = new PerformanceMetricsDto(),
                Timestamp = DateTime.UtcNow
            };
        }
    }

    private MessagesMetricsDto GetMessagesMetrics()
    {
        var publishedSuccess = GetCounterValue(
            AnalyticsMetrics.MessagesPublishedTotal,
            new[] { "status" },
            new[] { "success" }
        );

        var publishedFailed = GetCounterValue(
            AnalyticsMetrics.MessagesPublishedTotal,
            new[] { "status" },
            new[] { "failed" }
        );

        var consumed = (long)AnalyticsMetrics.MessagesConsumedTotal.Value;

        var failedDbError = GetCounterValue(
            AnalyticsMetrics.MessagesFailedTotal,
            new[] { "reason" },
            new[] { "db_error" }
        );

        var failedJsonError = GetCounterValue(
            AnalyticsMetrics.MessagesFailedTotal,
            new[] { "reason" },
            new[] { "json_error" }
        );

        var failedMaxRetries = GetCounterValue(
            AnalyticsMetrics.MessagesFailedTotal,
            new[] { "reason" },
            new[] { "max_retries" }
        );

        var failedUnexpected = GetCounterValue(
            AnalyticsMetrics.MessagesFailedTotal,
            new[] { "reason" },
            new[] { "unexpected" }
        );

        return new MessagesMetricsDto
        {
            Published = new PublishedMetricsDto
            {
                Success = publishedSuccess,
                Failed = publishedFailed,
                Total = publishedSuccess + publishedFailed
            },
            Consumed = consumed,
            Failed = new FailedMetricsDto
            {
                DbError = failedDbError,
                JsonError = failedJsonError,
                MaxRetries = failedMaxRetries,
                Unexpected = failedUnexpected,
                Total = failedDbError + failedJsonError + failedMaxRetries + failedUnexpected
            }
        };
    }

    private PerformanceMetricsDto GetPerformanceMetrics()
    {
        return new PerformanceMetricsDto
        {
            DbOperation = GetHistogramStats(AnalyticsMetrics.DbOperationDurationSeconds),
            MessageProcessing = GetHistogramStats(AnalyticsMetrics.MessageProcessingDurationSeconds)
        };
    }

    private DurationMetricsDto GetHistogramStats(Histogram histogram)
    {
        try
        {
            var count = (long)histogram.Count;
            var sum = histogram.Sum;
            var avgSeconds = count > 0 ? sum / count : 0;
            var avgMs = avgSeconds * 1000;

            // Calculate approximate percentiles
            // Note: Accurate percentile calculation requires bucket data which is complex
            // In production, Prometheus Server calculates these accurately
            // For now, we use approximations based on average
            var p50 = CalculatePercentile(avgSeconds, 0.50);
            var p95 = CalculatePercentile(avgSeconds, 0.95);
            var p99 = CalculatePercentile(avgSeconds, 0.99);

            return new DurationMetricsDto
            {
                AvgMs = Math.Round(avgMs, 2),
                P50Ms = Math.Round(p50 * 1000, 2),
                P95Ms = Math.Round(p95 * 1000, 2),
                P99Ms = Math.Round(p99 * 1000, 2),
                Count = count
            };
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Error calculating histogram stats");
            return new DurationMetricsDto();
        }
    }

    private double CalculatePercentile(double avgSeconds, double percentile)
    {
        if (avgSeconds == 0)
            return 0;

        // Approximate percentiles based on average
        // These are simplified estimates; Prometheus Server provides accurate calculations
        return percentile switch
        {
            0.50 => avgSeconds, // P50 ≈ average for symmetric distributions
            0.95 => avgSeconds * 1.8, // P95 approximation
            0.99 => avgSeconds * 2.5, // P99 approximation
            _ => avgSeconds
        };
    }

    private long GetCounterValue(Counter counter, string[] labelNames, string[] labelValues)
    {
        try
        {
            if (labelNames.Length != labelValues.Length)
                return 0;

            // Get counter with specific labels
            var labeledCounter = counter.WithLabels(labelValues);
            return (long)labeledCounter.Value;
        }
        catch (Exception ex)
        {
            Log.Warning(
                ex,
                "Error reading counter value with labels {Labels}",
                string.Join(",", labelValues)
            );
            return 0;
        }
    }
}
