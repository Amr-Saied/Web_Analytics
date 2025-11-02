using Prometheus;

namespace WebAnalytics.Api.Services;

/// <summary>
/// Centralized Prometheus metrics definitions for analytics tracking.
/// All metrics are exposed via /metrics endpoint.
/// </summary>
public static class AnalyticsMetrics
{
    /// <summary>
    /// Counter for total messages published to RabbitMQ
    /// </summary>
    public static readonly Counter MessagesPublishedTotal = Metrics.CreateCounter(
        "messages_published_total",
        "Total number of messages published to RabbitMQ",
        new CounterConfiguration
        {
            LabelNames = new[] { "status" } // success, failed
        }
    );

    /// <summary>
    /// Counter for total messages consumed from RabbitMQ queue
    /// </summary>
    public static readonly Counter MessagesConsumedTotal = Metrics.CreateCounter(
        "messages_consumed_total",
        "Total number of messages consumed from RabbitMQ queue"
    );

    /// <summary>
    /// Counter for total messages that failed processing and sent to DLQ
    /// </summary>
    public static readonly Counter MessagesFailedTotal = Metrics.CreateCounter(
        "messages_failed_total",
        "Total number of messages that failed processing and sent to Dead Letter Queue",
        new CounterConfiguration
        {
            LabelNames = new[] { "reason" } // db_error, json_error, max_retries
        }
    );

    /// <summary>
    /// Histogram for database operation duration (save + aggregation)
    /// </summary>
    public static readonly Histogram DbOperationDurationSeconds = Metrics.CreateHistogram(
        "db_operation_duration_seconds",
        "Duration of database operations (save and aggregation) in seconds",
        new HistogramConfiguration
        {
            Buckets = Histogram.ExponentialBuckets(0.001, 2, 10) // 1ms to ~1s
        }
    );

    /// <summary>
    /// Histogram for message processing duration (from consume to ACK)
    /// </summary>
    public static readonly Histogram MessageProcessingDurationSeconds = Metrics.CreateHistogram(
        "message_processing_duration_seconds",
        "Duration of complete message processing (consume to ACK) in seconds",
        new HistogramConfiguration
        {
            Buckets = Histogram.ExponentialBuckets(0.01, 2, 10) // 10ms to ~10s
        }
    );
}
