using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using Serilog;
using WebAnalytics.Shared.Data;
using WebAnalytics.Worker;
using WebAnalytics.Worker.Services;

try
{
    var builder = Host.CreateApplicationBuilder(args);

    // Configure Serilog - reads from appsettings.json
    // Use the builder's configuration to set up Serilog
    Log.Logger = new LoggerConfiguration()
        .ReadFrom.Configuration(builder.Configuration)
        .Enrich.FromLogContext()
        .CreateLogger();

    builder.Services.AddSerilog();

    Log.Information("Starting Web Analytics Worker");

    // Add DbContext
    builder.Services.AddDbContext<WebAnalyticsDbContext>(options =>
        options.UseSqlServer(
            builder.Configuration.GetConnectionString("DefaultConnection"),
            b => b.MigrationsAssembly("WebAnalytics.Api")
        )
    );

    // Configure RabbitMQ
    var rabbitMQSection = builder.Configuration.GetSection("RabbitMQ");
    builder.Services.AddSingleton<IConnectionFactory>(sp =>
    {
        return new ConnectionFactory
        {
            HostName = rabbitMQSection["HostName"] ?? "localhost",
            Port = int.Parse(rabbitMQSection["Port"] ?? "5672"),
            UserName = rabbitMQSection["UserName"] ?? "guest",
            Password = rabbitMQSection["Password"] ?? "guest",
            VirtualHost = rabbitMQSection["VirtualHost"] ?? "/"
        };
    });

    // Register consumer service
    builder.Services.AddHostedService<AnalyticsConsumerService>();

    var host = builder.Build();
    host.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Worker terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}
