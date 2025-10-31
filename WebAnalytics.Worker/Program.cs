using Microsoft.EntityFrameworkCore;
using Serilog;
using WebAnalytics.Shared.Data;
using WebAnalytics.Worker;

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

    builder.Services.AddHostedService<Worker>();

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
