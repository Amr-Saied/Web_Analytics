using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using Serilog;
using WebAnalytics.Shared.DTOs;

namespace WebAnalytics.Api.Services;

public interface IRabbitMQPublisher
{
    void PublishAnalyticsData(AnalyticsDataDto data);
}

public class RabbitMQPublisher : IRabbitMQPublisher, IDisposable
{
    private readonly IConnectionFactory _connectionFactory;
    private IConnection? _connection;
    private IModel? _channel;
    private readonly object _lock = new object();
    private const string ExchangeName = "analytics.raw";
    private const string QueueName = "analytics.raw.q";
    private const string RoutingKey = "analytics.raw";

    public RabbitMQPublisher(IConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
        // Lazy initialization - don't connect until first publish
    }

    private void EnsureConnected()
    {
        if (_connection != null && _connection.IsOpen && _channel != null && _channel.IsOpen)
        {
            return;
        }

        lock (_lock)
        {
            if (_connection != null && _connection.IsOpen && _channel != null && _channel.IsOpen)
            {
                return;
            }

            // Close existing connections if they exist but are not open
            _channel?.Close();
            _channel?.Dispose();
            _connection?.Close();
            _connection?.Dispose();

            // Create new connection (with timeout handled by ConnectionFactory configuration)
            _connection = _connectionFactory.CreateConnection();
            _channel = _connection.CreateModel();

            // Declare exchange
            _channel.ExchangeDeclare(
                exchange: ExchangeName,
                type: ExchangeType.Direct,
                durable: true,
                autoDelete: false
            );

            // Declare queue
            _channel.QueueDeclare(
                queue: QueueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null
            );

            // Bind queue to exchange
            _channel.QueueBind(queue: QueueName, exchange: ExchangeName, routingKey: RoutingKey);

            Log.Information(
                "RabbitMQ exchange '{ExchangeName}' and queue '{QueueName}' declared",
                ExchangeName,
                QueueName
            );
        }
    }

    public void PublishAnalyticsData(AnalyticsDataDto data)
    {
        try
        {
            // Ensure connection is established (lazy initialization)
            EnsureConnected();

            if (_channel == null || !_channel.IsOpen)
            {
                throw new InvalidOperationException("RabbitMQ channel is not available");
            }

            var json = JsonSerializer.Serialize(data);
            var body = Encoding.UTF8.GetBytes(json);

            var properties = _channel.CreateBasicProperties();
            properties.Persistent = true; // Make message persistent
            properties.Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            properties.MessageId = Guid.NewGuid().ToString();
            properties.Headers = new Dictionary<string, object>
            {
                { "source", "WebAnalytics.API" },
                { "content-type", "application/json" }
            };

            _channel.BasicPublish(
                exchange: ExchangeName,
                routingKey: RoutingKey,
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

    public void Dispose()
    {
        lock (_lock)
        {
            _channel?.Close();
            _channel?.Dispose();
            _connection?.Close();
            _connection?.Dispose();
        }
    }
}
