using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using Serilog;
using WebAnalytics.Shared.DTOs;

namespace WebAnalytics.Api.Services;

public interface IRabbitMQPublisher
{
    Task PublishAnalyticsDataAsync(AnalyticsDataDto data);
}

public class RabbitMQPublisher : IRabbitMQPublisher, IAsyncDisposable
{
    private readonly IConnectionFactory _connectionFactory;
    private IConnection? _connection;
    private IChannel? _channel;
    private readonly SemaphoreSlim _lock = new SemaphoreSlim(1, 1);
    private const string ExchangeName = "analytics.raw";
    private const string QueueName = "analytics.raw.q";
    private const string RoutingKey = "analytics.raw";
    private const string DlqQueueName = "analytics.dlq";

    public RabbitMQPublisher(IConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
        // Lazy initialization - don't connect until first publish
    }

    private async Task EnsureConnectedAsync(CancellationToken cancellationToken = default)
    {
        if (_connection != null && _connection.IsOpen && _channel != null && _channel.IsOpen)
        {
            return;
        }

        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_connection != null && _connection.IsOpen && _channel != null && _channel.IsOpen)
            {
                return;
            }

            // Close existing connections if they exist but are not open
            if (_channel != null)
            {
                await _channel.CloseAsync(cancellationToken);
                await _channel.DisposeAsync();
            }
            if (_connection != null)
            {
                await _connection.CloseAsync(cancellationToken);
                await _connection.DisposeAsync();
            }

            // Create new connection (with timeout handled by ConnectionFactory configuration)
            _connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
            _channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);

            // Declare exchange
            await _channel.ExchangeDeclareAsync(
                exchange: ExchangeName,
                type: ExchangeType.Direct,
                durable: true,
                autoDelete: false,
                cancellationToken: cancellationToken
            );

            // Declare Dead Letter Queue (DLQ) first
            await _channel.QueueDeclareAsync(
                queue: DlqQueueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: cancellationToken
            );

            // Declare main queue with DLQ configuration
            var queueArgs = new Dictionary<string, object?>
            {
                { "x-dead-letter-exchange", "" },
                { "x-dead-letter-routing-key", DlqQueueName }
            };

            await _channel.QueueDeclareAsync(
                queue: QueueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: queueArgs,
                cancellationToken: cancellationToken
            );

            // Bind queue to exchange
            await _channel.QueueBindAsync(
                queue: QueueName,
                exchange: ExchangeName,
                routingKey: RoutingKey,
                cancellationToken: cancellationToken
            );

            Log.Information(
                "RabbitMQ exchange '{ExchangeName}', queue '{QueueName}', and DLQ '{DlqQueueName}' declared",
                ExchangeName,
                QueueName,
                DlqQueueName
            );
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task PublishAnalyticsDataAsync(AnalyticsDataDto data)
    {
        try
        {
            // Ensure connection is established (lazy initialization)
            await EnsureConnectedAsync();

            if (_channel == null || !_channel.IsOpen)
            {
                throw new InvalidOperationException("RabbitMQ channel is not available");
            }

            var json = JsonSerializer.Serialize(data);
            var body = Encoding.UTF8.GetBytes(json);

            var properties = new BasicProperties
            {
                Persistent = true, // Make message persistent
                Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds()),
                MessageId = Guid.NewGuid().ToString(),
                Headers = new Dictionary<string, object?>
                {
                    { "source", "WebAnalytics.API" },
                    { "content-type", "application/json" }
                }
            };

            await _channel.BasicPublishAsync(
                exchange: ExchangeName,
                routingKey: RoutingKey,
                mandatory: false,
                basicProperties: properties,
                body: body
            );

            Log.Information(
                "Published analytics data to RabbitMQ: Page={Page}, Date={Date}, Users={Users}",
                data.Page,
                data.Date,
                data.Users
            );
        }
        catch (Exception ex)
        {
            Log.Error(
                ex,
                "Failed to publish analytics data to RabbitMQ: Page={Page}, Date={Date}",
                data.Page,
                data.Date
            );
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _lock.WaitAsync();
        try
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

            _lock.Dispose();
        }
        catch
        {
            _lock.Release();
            throw;
        }
    }
}
