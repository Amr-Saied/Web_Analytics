using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Serilog;
using WebAnalytics.Shared.Data;
using WebAnalytics.Shared.DTOs;
using WebAnalytics.Shared.Entities;

namespace WebAnalytics.Worker.Services;

/// <summary>
/// Background service that consumes analytics data from RabbitMQ queue,
/// processes messages, persists to database, and aggregates daily statistics.
/// Implements retry logic with exponential backoff and Dead Letter Queue (DLQ) for failed messages.
/// </summary>
public class AnalyticsConsumerService : BackgroundService, IAsyncDisposable
{
    private readonly IConnectionFactory _connectionFactory;
    private readonly IServiceProvider _serviceProvider;
    private IConnection? _connection;
    private IChannel? _channel;
    private const string ExchangeName = "analytics.raw";
    private const string QueueName = "analytics.raw.q";
    private const string RoutingKey = "analytics.raw";
    private const string DlqQueueName = "analytics.dlq";
    private const int MaxRetries = 3;
    private static readonly int[] BackoffDelays = { 1000, 2000, 4000 }; // 1s, 2s, 4s

    public AnalyticsConsumerService(
        IConnectionFactory connectionFactory,
        IServiceProvider serviceProvider
    )
    {
        _connectionFactory = connectionFactory;
        _serviceProvider = serviceProvider;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Log.Information("Analytics Consumer Service starting...");

        try
        {
            // Connect to RabbitMQ
            _connection = await _connectionFactory.CreateConnectionAsync(stoppingToken);
            _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);

            // Declare exchange (in case it doesn't exist yet)
            await _channel.ExchangeDeclareAsync(
                exchange: ExchangeName,
                type: ExchangeType.Direct,
                durable: true,
                autoDelete: false,
                cancellationToken: stoppingToken
            );

            // Declare Dead Letter Queue (DLQ) first
            await _channel.QueueDeclareAsync(
                queue: DlqQueueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: stoppingToken
            );

            // Declare main queue with DLQ configuration
            var queueArgs = new Dictionary<string, object?>
            {
                { "x-dead-letter-exchange", "" }, // Default exchange
                { "x-dead-letter-routing-key", DlqQueueName }
            };

            await _channel.QueueDeclareAsync(
                queue: QueueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: queueArgs,
                cancellationToken: stoppingToken
            );

            // Bind queue to exchange
            await _channel.QueueBindAsync(
                queue: QueueName,
                exchange: ExchangeName,
                routingKey: RoutingKey,
                cancellationToken: stoppingToken
            );

            Log.Information(
                "Connected to RabbitMQ. Listening on queue: {QueueName}, DLQ: {DlqQueueName}",
                QueueName,
                DlqQueueName
            );

            // Configure consumer
            var consumer = new AsyncEventingBasicConsumer(_channel);
            consumer.ReceivedAsync += async (model, ea) =>
            {
                var body = ea.Body.ToArray();
                var messageId = ea.BasicProperties.MessageId ?? Guid.NewGuid().ToString();
                var deliveryTag = ea.DeliveryTag;
                var processingStopwatch = System.Diagnostics.Stopwatch.StartNew();

                try
                {
                    // Track message consumed
                    AnalyticsWorkerMetrics.MessagesConsumedTotal.Inc();

                    // Parse message
                    var message = Encoding.UTF8.GetString(body);
                    Log.Information("Received message {MessageId} from queue", messageId);

                    // Deserialize JSON to AnalyticsDataDto
                    var analyticsData = JsonSerializer.Deserialize<AnalyticsDataDto>(message);
                    if (analyticsData == null)
                    {
                        processingStopwatch.Stop();
                        Log.Warning(
                            "Failed to deserialize message {MessageId}: null result",
                            messageId
                        );
                        AnalyticsWorkerMetrics.MessagesFailedTotal.WithLabels("json_error").Inc();
                        await PublishToDLQ(body, "Deserialization returned null", messageId, 0);
                        await _channel.BasicNackAsync(deliveryTag, false, false);
                        return;
                    }

                    Log.Information(
                        "Parsed analytics data: Page={Page}, Date={Date}, Users={Users}, Sessions={Sessions}, Views={Views}",
                        analyticsData.Page,
                        analyticsData.Date,
                        analyticsData.Users,
                        analyticsData.Sessions,
                        analyticsData.Views
                    );

                    // Process message with retry logic
                    await ProcessMessageWithRetry(analyticsData, body, deliveryTag, messageId);

                    // Track successful processing duration
                    processingStopwatch.Stop();
                    AnalyticsWorkerMetrics.MessageProcessingDurationSeconds.Observe(
                        processingStopwatch.Elapsed.TotalSeconds
                    );
                }
                catch (JsonException ex)
                {
                    processingStopwatch.Stop();
                    Log.Error(ex, "Failed to parse JSON for message {MessageId}", messageId);
                    AnalyticsWorkerMetrics.MessagesFailedTotal.WithLabels("json_error").Inc();
                    await PublishToDLQ(body, $"JSON parsing error: {ex.Message}", messageId, 0);
                    await _channel.BasicNackAsync(deliveryTag, false, false);
                }
                catch (Exception ex)
                {
                    processingStopwatch.Stop();
                    Log.Error(ex, "Unexpected error processing message {MessageId}", messageId);
                    AnalyticsWorkerMetrics.MessagesFailedTotal.WithLabels("unexpected").Inc();
                    await PublishToDLQ(body, $"Unexpected error: {ex.Message}", messageId, 0);
                    await _channel.BasicNackAsync(deliveryTag, false, false);
                }
            };

            // Start consuming with manual acknowledgment
            await _channel.BasicConsumeAsync(
                queue: QueueName,
                autoAck: false, // Manual acknowledgment
                consumer: consumer,
                cancellationToken: stoppingToken
            );

            Log.Information("Consumer started. Waiting for messages...");

            // Keep running until cancellation is requested
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(1000, stoppingToken);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Fatal error in Analytics Consumer Service");
            throw;
        }
    }

    /// <summary>
    /// Processes a message with retry logic and exponential backoff for transient errors.
    /// </summary>
    private async Task ProcessMessageWithRetry(
        AnalyticsDataDto analyticsData,
        byte[] originalBody,
        ulong deliveryTag,
        string messageId
    )
    {
        int retryCount = 0;

        while (true)
        {
            try
            {
                // Save to database with transaction
                await SaveToDatabaseAsync(analyticsData);

                // Success! ACK and exit
                await _channel!.BasicAckAsync(deliveryTag, false);
                Log.Information(
                    "Message {MessageId} saved to database and acknowledged (Page={Page}, Date={Date})",
                    messageId,
                    analyticsData.Page,
                    analyticsData.Date
                );
                return;
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException sqlEx)
            {
                // Database error - check if transient
                if (IsTransientSqlError(sqlEx.Number) && retryCount < MaxRetries)
                {
                    // Transient error → Retry
                    retryCount++;
                    Log.Warning(
                        "Transient DB error (Code: {SqlErrorCode}), retry {RetryCount}/{MaxRetries} for message {MessageId}: {Error}",
                        sqlEx.Number,
                        retryCount,
                        MaxRetries,
                        messageId,
                        ex.Message
                    );
                    await Task.Delay(BackoffDelays[retryCount - 1]);
                    continue; // Retry
                }

                // Non-transient or max retries → DLQ
                Log.Error(
                    ex,
                    "DB error after {RetryCount} attempts for message {MessageId}, sending to DLQ",
                    retryCount,
                    messageId
                );
                AnalyticsWorkerMetrics.MessagesFailedTotal.WithLabels("db_error").Inc();
                await PublishToDLQ(
                    originalBody,
                    $"Database error: {ex.Message}",
                    messageId,
                    retryCount
                );
                await _channel!.BasicNackAsync(deliveryTag, false, false);
                return;
            }
            catch (Exception ex)
            {
                // Unexpected error → Retry cautiously
                if (retryCount < MaxRetries)
                {
                    retryCount++;
                    Log.Warning(
                        "Unexpected error, retry {RetryCount}/{MaxRetries} for message {MessageId}: {Error}",
                        retryCount,
                        MaxRetries,
                        messageId,
                        ex.Message
                    );
                    await Task.Delay(BackoffDelays[retryCount - 1]);
                    continue; // Retry
                }

                // Max retries → DLQ
                Log.Error(
                    ex,
                    "Failed after {RetryCount} attempts for message {MessageId}, sending to DLQ",
                    retryCount,
                    messageId
                );
                AnalyticsWorkerMetrics.MessagesFailedTotal.WithLabels("max_retries").Inc();
                await PublishToDLQ(
                    originalBody,
                    $"Max retries exceeded: {ex.Message}",
                    messageId,
                    retryCount
                );
                await _channel!.BasicNackAsync(deliveryTag, false, false);
                return;
            }
        }
    }

    /// <summary>
    /// Saves analytics data to database and aggregates daily statistics.
    /// Uses a transaction to ensure atomicity.
    /// </summary>
    private async Task SaveToDatabaseAsync(AnalyticsDataDto data)
    {
        // Track DB operation duration
        var dbStopwatch = System.Diagnostics.Stopwatch.StartNew();

        // Create a scope to get a DbContext instance
        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<WebAnalyticsDbContext>();

        // Start transaction for atomicity
        using var transaction = await context.Database.BeginTransactionAsync();

        try
        {
            // 1. Save raw data
            var rawData = new RawData
            {
                Id = Guid.NewGuid(),
                Date = data.Date,
                Page = data.Page,
                Users = data.Users,
                Sessions = data.Sessions,
                Views = data.Views,
                PerformanceScore = data.PerformanceScore,
                LCPms = data.LCP_ms,
                ReceivedAt = DateTime.UtcNow
            };

            context.RawData.Add(rawData);
            await context.SaveChangesAsync();

            Log.Debug(
                "Raw data saved: Id={Id}, Page={Page}, Date={Date}",
                rawData.Id,
                rawData.Page,
                rawData.Date
            );

            // 2. Aggregate daily statistics
            var dateOnly = data.Date.Date; // Get date without time
            var dailyStat = await context.DailyStats.FirstOrDefaultAsync(ds =>
                ds.Date.Date == dateOnly
            );

            if (dailyStat == null)
            {
                // First record for this date - CREATE
                dailyStat = new DailyStats
                {
                    Id = Guid.NewGuid(),
                    Date = dateOnly,
                    TotalUsers = data.Users,
                    TotalSessions = data.Sessions,
                    TotalViews = data.Views,
                    AvgPerformance = data.PerformanceScore,
                    LastUpdatedAt = DateTime.UtcNow
                };
                context.DailyStats.Add(dailyStat);

                Log.Debug(
                    "Created new daily stats: Date={Date}, Users={Users}, Sessions={Sessions}, Views={Views}, AvgPerf={AvgPerf}",
                    dailyStat.Date,
                    dailyStat.TotalUsers,
                    dailyStat.TotalSessions,
                    dailyStat.TotalViews,
                    dailyStat.AvgPerformance
                );
            }
            else
            {
                // Record exists - UPDATE
                dailyStat.TotalUsers += data.Users;
                dailyStat.TotalSessions += data.Sessions;
                dailyStat.TotalViews += data.Views;

                // Recalculate average performance from all RawData for this date
                var avgPerformance = await context
                    .RawData.Where(r => r.Date.Date == dateOnly)
                    .AverageAsync(r => r.PerformanceScore);

                dailyStat.AvgPerformance = avgPerformance;
                dailyStat.LastUpdatedAt = DateTime.UtcNow;

                Log.Debug(
                    "Updated daily stats: Date={Date}, Users={Users}, Sessions={Sessions}, Views={Views}, AvgPerf={AvgPerf}",
                    dailyStat.Date,
                    dailyStat.TotalUsers,
                    dailyStat.TotalSessions,
                    dailyStat.TotalViews,
                    dailyStat.AvgPerformance
                );
            }

            await context.SaveChangesAsync();
            await transaction.CommitAsync();

            // Track DB operation duration
            dbStopwatch.Stop();
            AnalyticsWorkerMetrics.DbOperationDurationSeconds.Observe(
                dbStopwatch.Elapsed.TotalSeconds
            );

            Log.Information(
                "Successfully saved and aggregated: Page={Page}, Date={Date}, DailyTotals=(Users:{Users}, Sessions:{Sessions}, Views:{Views})",
                data.Page,
                data.Date,
                dailyStat.TotalUsers,
                dailyStat.TotalSessions,
                dailyStat.TotalViews
            );
        }
        catch (Exception)
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    /// <summary>
    /// Publishes a failed message to the Dead Letter Queue with metadata.
    /// </summary>
    private async Task PublishToDLQ(
        byte[] originalBody,
        string failureReason,
        string messageId,
        int attempts
    )
    {
        try
        {
            var properties = new BasicProperties
            {
                Persistent = true,
                MessageId = messageId,
                Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds()),
                Headers = new Dictionary<string, object?>
                {
                    { "x-reason", "Processing failed" },
                    { "x-failure-reason", failureReason },
                    { "x-attempts", attempts },
                    { "x-original-timestamp", DateTimeOffset.UtcNow.ToUnixTimeSeconds() },
                    { "x-failed-at", DateTime.UtcNow.ToString("O") }
                }
            };

            await _channel!.BasicPublishAsync(
                exchange: "",
                routingKey: DlqQueueName,
                mandatory: false,
                basicProperties: properties,
                body: originalBody
            );

            Log.Warning(
                "Message {MessageId} published to DLQ after {Attempts} attempts. Reason: {Reason}",
                messageId,
                attempts,
                failureReason
            );
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to publish message {MessageId} to DLQ", messageId);
        }
    }

    /// <summary>
    /// Determines if a SQL error is transient (temporary) and worth retrying.
    /// </summary>
    private bool IsTransientSqlError(int errorNumber)
    {
        // SQL Server transient error codes
        // Reference: https://learn.microsoft.com/en-us/azure/azure-sql/database/troubleshoot-common-errors-issues
        return errorNumber == -2 // Timeout
            || errorNumber == 1205 // Deadlock
            || errorNumber == 1222 // Lock timeout
            || errorNumber == 40197 // Connection lost
            || errorNumber == 40501 // Service busy
            || errorNumber == 40613 // Database unavailable
            || errorNumber == 49918 // Cannot process request
            || errorNumber == 49919 // Cannot process create/update
            || errorNumber == 49920; // Cannot process request (resource limit)
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel != null)
        {
            await _channel.CloseAsync();
            await _channel.DisposeAsync();
        }

        if (_connection != null)
        {
            await _connection.CloseAsync();
            await _connection.DisposeAsync();
        }

        GC.SuppressFinalize(this);
    }

    public override void Dispose()
    {
        _channel?.Dispose();
        _connection?.Dispose();
        base.Dispose();
    }
}
