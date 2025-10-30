using Microsoft.EntityFrameworkCore;
using WebAnalytics.Shared.Data;
using WebAnalytics.Worker;

var builder = Host.CreateApplicationBuilder(args);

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
