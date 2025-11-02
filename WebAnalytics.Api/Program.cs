using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Prometheus;
using RabbitMQ.Client;
using Serilog;
using WebAnalytics.Api.HealthChecks;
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

    // Configure CORS for frontend access
    builder.Services.AddCors(options =>
    {
        options.AddPolicy(
            "AllowFrontend",
            policy =>
            {
                policy
                    .WithOrigins("http://localhost:4200", "http://localhost") // Angular dev server and Docker frontend
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .AllowCredentials();
            }
        );
    });

    // Configure Swagger with JWT support
    builder.Services.AddSwaggerGen(options =>
    {
        options.SwaggerDoc(
            "v1",
            new OpenApiInfo
            {
                Title = "Web Analytics API",
                Version = "v1",
                Description = "API for web analytics data aggregation with JWT authentication"
            }
        );

        // Add JWT authentication to Swagger
        options.AddSecurityDefinition(
            "Bearer",
            new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "Bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description =
                    "Enter your JWT token in the text box below. Example: 'eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...'"
            }
        );

        options.AddSecurityRequirement(
            new OpenApiSecurityRequirement
            {
                {
                    new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference
                        {
                            Type = ReferenceType.SecurityScheme,
                            Id = "Bearer"
                        }
                    },
                    Array.Empty<string>()
                }
            }
        );
    });

    // Configure JWT Authentication
    var jwtSettings = builder.Configuration.GetSection("Jwt");
    var secretKey =
        jwtSettings["SecretKey"]
        ?? throw new InvalidOperationException("JWT SecretKey not configured");

    builder
        .Services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = jwtSettings["Issuer"],
                ValidAudience = jwtSettings["Audience"],
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey)),
                ClockSkew = TimeSpan.Zero
            };
        });

    builder.Services.AddAuthorization();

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
    builder.Services.AddScoped<IUserService, UserService>();
    builder.Services.AddSingleton<MetricsService>();

    // Register health checks (scalable architecture - add more checks here as needed)
    builder
        .Services.AddHealthChecks()
        .AddCheck<DatabaseHealthCheck>("database", tags: new[] { "db", "sql", "ready" })
        .AddCheck<RabbitMQHealthCheck>("rabbitmq", tags: new[] { "messaging", "ready" });
    // Future expansions can be added here:
    // .AddCheck<DiskSpaceHealthCheck>("diskspace", tags: new[] { "infrastructure" })
    // .AddCheck<MemoryHealthCheck>("memory", tags: new[] { "infrastructure" })

    var app = builder.Build();

    // Apply database migrations automatically on startup
    Log.Information("Applying database migrations...");
    using (var scope = app.Services.CreateScope())
    {
        var context = scope.ServiceProvider.GetRequiredService<WebAnalyticsDbContext>();
        try
        {
            context.Database.Migrate();
            Log.Information("Database migrations applied successfully");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error applying database migrations");
            throw;
        }
    }

    // Configure the HTTP request pipeline.
    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI();
    }

    app.UseHttpsRedirection();

    // Enable CORS (must be before UseAuthentication/UseAuthorization)
    app.UseCors("AllowFrontend");

    // Enable Prometheus metrics
    // This exposes /metrics endpoint and tracks HTTP requests automatically
    app.UseMetricServer(); // Exposes /metrics endpoint
    app.UseHttpMetrics(); // Tracks HTTP request metrics automatically

    app.UseAuthentication();
    app.UseAuthorization();

    // Health check endpoints (scalable - add more endpoints as needed)
    // Simple endpoint for Docker healthcheck (returns 200/503)
    app.MapHealthChecks("/health");

    // Detailed JSON endpoint for monitoring and debugging
    app.MapHealthChecks(
        "/health/detail",
        new HealthCheckOptions
        {
            ResponseWriter = async (context, report) =>
            {
                context.Response.ContentType = "application/json";
                var result = JsonSerializer.Serialize(
                    new
                    {
                        status = report.Status.ToString(),
                        timestamp = DateTime.UtcNow,
                        totalDuration = report.TotalDuration.TotalMilliseconds,
                        checks = report.Entries.Select(e => new
                        {
                            name = e.Key,
                            status = e.Value.Status.ToString(),
                            description = e.Value.Description,
                            duration = e.Value.Duration.TotalMilliseconds,
                            exception = e.Value.Exception?.Message,
                            tags = e.Value.Tags
                        })
                    },
                    new JsonSerializerOptions { WriteIndented = true }
                );
                await context.Response.WriteAsync(result);
            }
        }
    );

    // Future: Add readiness and liveness probes for Kubernetes
    // app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
    // app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });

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
