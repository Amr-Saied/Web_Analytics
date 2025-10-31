using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using Serilog;
using WebAnalytics.Api.Services;
using WebAnalytics.Api.Services.Adapters;
using WebAnalytics.Shared.Data;

try
{
    var builder = WebApplication.CreateBuilder(args);

    // Configure Serilog - reads from appsettings.json
    builder.Host.UseSerilog(
        (context, services, configuration) =>
            configuration.ReadFrom.Configuration(context.Configuration).Enrich.FromLogContext()
    );

    Log.Information("Starting Web Analytics API");

    // Add services to the container.
    builder.Services.AddControllers();
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen();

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

    // Register services
    builder.Services.AddScoped<GoogleAnalyticsAdapter>();
    builder.Services.AddScoped<PageSpeedInsightsAdapter>();
    builder.Services.AddScoped<AnalyticsDataCombiner>();
    builder.Services.AddSingleton<IRabbitMQPublisher, RabbitMQPublisher>();

    var app = builder.Build();

    // Configure the HTTP request pipeline.
    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI();
    }

    app.UseHttpsRedirection();

    app.UseAuthorization();

    app.MapControllers();

    Log.Information("Web Analytics API started and listening");
    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}
