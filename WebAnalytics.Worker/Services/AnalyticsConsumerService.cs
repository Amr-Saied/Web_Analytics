using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Serilog;
using WebAnalytics.Shared.DTOs;

namespace WebAnalytics.Worker.Services;

/// <summary>
/// Background service that consumes analytics data from RabbitMQ queue,
/// processes messages, and persists them to the database.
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

            // Declare queue (in case it doesn't exist yet)
            await _channel.QueueDeclareAsync(
                queue: QueueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: stoppingToken
            );

            // Bind queue to exchange
            await _channel.QueueBindAsync(
                queue: QueueName,
                exchange: ExchangeName,
                routingKey: RoutingKey,
                cancellationToken: stoppingToken
            );

            Log.Information("Connected to RabbitMQ. Listening on queue: {QueueName}", QueueName);

            // Configure consumer
            var consumer = new AsyncEventingBasicConsumer(_channel);
            consumer.ReceivedAsync += async (model, ea) =>
            {
                var body = ea.Body.ToArray();
                var messageId = ea.BasicProperties.MessageId ?? Guid.NewGuid().ToString();
                var deliveryTag = ea.DeliveryTag;

                try
                {
                    // Parse message
                    var message = Encoding.UTF8.GetString(body);
                    Log.Information("Received message {MessageId} from queue", messageId);

                    // Deserialize JSON to AnalyticsDataDto
                    var analyticsData = JsonSerializer.Deserialize<AnalyticsDataDto>(message);
                    if (analyticsData == null)
                    {
                        Log.Warning(
                            "Failed to deserialize message {MessageId}: null result",
                            messageId
                        );
                        await _channel.BasicNackAsync(deliveryTag, false, false); // Don't requeue invalid messages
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

                    // Process message (Phase 7 will add DB persistence and aggregation)
                    // For now, just log that we received it
                    Log.Information(
                        "Message {MessageId} processed successfully. DB persistence will be added in Phase 7.",
                        messageId
                    );

                    // Acknowledge message after successful processing
                    await _channel.BasicAckAsync(deliveryTag, false);
                    Log.Information("Message {MessageId} acknowledged", messageId);
                }
                catch (JsonException ex)
                {
                    Log.Error(ex, "Failed to parse JSON for message {MessageId}", messageId);
                    // NACK and don't requeue invalid JSON
                    await _channel.BasicNackAsync(deliveryTag, false, false);
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Error processing message {MessageId}", messageId);
                    // NACK and requeue for retry (Phase 7 will add retry logic)
                    await _channel.BasicNackAsync(deliveryTag, false, true);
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
