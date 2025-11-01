using Microsoft.Extensions.Diagnostics.HealthChecks;
using RabbitMQ.Client;

namespace WebAnalytics.Api.HealthChecks;

/// <summary>
/// Health check for RabbitMQ connectivity
/// </summary>
public class RabbitMQHealthCheck : IHealthCheck
{
    private readonly IConnectionFactory _connectionFactory;

    public RabbitMQHealthCheck(IConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            // Test connection to RabbitMQ
            using var connection = await _connectionFactory.CreateConnectionAsync(
                cancellationToken
            );

            if (!connection.IsOpen)
            {
                return HealthCheckResult.Unhealthy("RabbitMQ connection is not open");
            }

            using var channel = await connection.CreateChannelAsync(
                cancellationToken: cancellationToken
            );

            if (!channel.IsOpen)
            {
                return HealthCheckResult.Unhealthy("RabbitMQ channel is not open");
            }

            return HealthCheckResult.Healthy("RabbitMQ is healthy and accessible");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("RabbitMQ health check failed", exception: ex);
        }
    }
}
