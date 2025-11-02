using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using WebAnalytics.Shared.Data;
using WebAnalytics.Shared.DTOs;
using WebAnalytics.Shared.Entities;

namespace WebAnalytics.Tests.Aggregation;

public class AnalyticsAggregationTests
{
    private WebAnalyticsDbContext GetContext()
    {
        var options = new DbContextOptionsBuilder<WebAnalyticsDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new WebAnalyticsDbContext(options);
    }

    [Fact]
    public async Task AggregateDailyStats_FirstRecordOfDay_CreatesNewDailyStat()
    {
        // Arrange
        await using var context = GetContext();

        var analyticsData = new AnalyticsDataDto
        {
            Page = "/home",
            Date = new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc),
            Users = 120,
            Sessions = 150,
            Views = 310,
            PerformanceScore = 0.92m,
            LCP_ms = 2100
        };

        // Act
        await SaveAndAggregate(context, analyticsData);

        // Assert
        var dailyStat = await context.DailyStats.FirstOrDefaultAsync();
        dailyStat.Should().NotBeNull();
        dailyStat!.Date.Should().Be(new DateTime(2025, 10, 20));
        dailyStat.TotalUsers.Should().Be(120);
        dailyStat.TotalSessions.Should().Be(150);
        dailyStat.TotalViews.Should().Be(310);
        dailyStat.AvgPerformance.Should().Be(0.92m);
        dailyStat.LastUpdatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task AggregateDailyStats_SecondRecordSameDay_UpdatesExistingDailyStat()
    {
        // Arrange
        await using var context = GetContext();

        var data1 = new AnalyticsDataDto
        {
            Page = "/home",
            Date = new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc),
            Users = 120,
            Sessions = 150,
            Views = 310,
            PerformanceScore = 0.92m,
            LCP_ms = 2100
        };

        var data2 = new AnalyticsDataDto
        {
            Page = "/about",
            Date = new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc),
            Users = 80,
            Sessions = 100,
            Views = 200,
            PerformanceScore = 0.85m,
            LCP_ms = 2200
        };

        // Act
        await SaveAndAggregate(context, data1);
        await SaveAndAggregate(context, data2);

        // Assert
        var dailyStats = await context.DailyStats.ToListAsync();
        dailyStats.Should().HaveCount(1);

        var dailyStat = dailyStats.First();
        dailyStat.TotalUsers.Should().Be(200); // 120 + 80
        dailyStat.TotalSessions.Should().Be(250); // 150 + 100
        dailyStat.TotalViews.Should().Be(510); // 310 + 200

        // Average should be recalculated from all RawData
        var avgPerformance = await context
            .RawData.Where(r => r.Date.Date == new DateTime(2025, 10, 20))
            .AverageAsync(r => r.PerformanceScore);
        dailyStat.AvgPerformance.Should().Be(avgPerformance); // (0.92 + 0.85) / 2 = 0.885
    }

    [Fact]
    public async Task AggregateDailyStats_DifferentDates_CreatesSeparateDailyStats()
    {
        // Arrange
        await using var context = GetContext();

        var data1 = new AnalyticsDataDto
        {
            Page = "/home",
            Date = new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc),
            Users = 120,
            Sessions = 150,
            Views = 310,
            PerformanceScore = 0.92m,
            LCP_ms = 2100
        };

        var data2 = new AnalyticsDataDto
        {
            Page = "/home",
            Date = new DateTime(2025, 10, 21, 0, 0, 0, DateTimeKind.Utc),
            Users = 130,
            Sessions = 160,
            Views = 320,
            PerformanceScore = 0.93m,
            LCP_ms = 2000
        };

        // Act
        await SaveAndAggregate(context, data1);
        await SaveAndAggregate(context, data2);

        // Assert
        var dailyStats = await context.DailyStats.ToListAsync();
        dailyStats.Should().HaveCount(2);

        var stat1 = dailyStats.First(s => s.Date.Date == new DateTime(2025, 10, 20));
        stat1.TotalUsers.Should().Be(120);
        stat1.TotalSessions.Should().Be(150);
        stat1.TotalViews.Should().Be(310);

        var stat2 = dailyStats.First(s => s.Date.Date == new DateTime(2025, 10, 21));
        stat2.TotalUsers.Should().Be(130);
        stat2.TotalSessions.Should().Be(160);
        stat2.TotalViews.Should().Be(320);
    }

    [Fact]
    public async Task AggregateDailyStats_RawDataAndDailyStats_BothPersisted()
    {
        // Arrange
        await using var context = GetContext();

        var analyticsData = new AnalyticsDataDto
        {
            Page = "/products",
            Date = new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc),
            Users = 200,
            Sessions = 250,
            Views = 450,
            PerformanceScore = 0.88m,
            LCP_ms = 2300
        };

        // Act
        await SaveAndAggregate(context, analyticsData);

        // Assert - Verify RawData
        var rawData = await context.RawData.FirstOrDefaultAsync();
        rawData.Should().NotBeNull();
        rawData!.Page.Should().Be("/products");
        rawData.Users.Should().Be(200);
        rawData.Sessions.Should().Be(250);
        rawData.Views.Should().Be(450);
        rawData.PerformanceScore.Should().Be(0.88m);

        // Assert - Verify DailyStats
        var dailyStat = await context.DailyStats.FirstOrDefaultAsync();
        dailyStat.Should().NotBeNull();
        dailyStat!.TotalUsers.Should().Be(200);
        dailyStat.TotalSessions.Should().Be(250);
        dailyStat.TotalViews.Should().Be(450);
    }

    [Fact]
    public async Task AggregateDailyStats_AverageRecalculation_UpdatesCorrectly()
    {
        // Arrange
        await using var context = GetContext();

        var data1 = new AnalyticsDataDto
        {
            Page = "/page1",
            Date = new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc),
            Users = 100,
            Sessions = 120,
            Views = 250,
            PerformanceScore = 0.50m, // 0.50
            LCP_ms = 3000
        };

        var data2 = new AnalyticsDataDto
        {
            Page = "/page2",
            Date = new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc),
            Users = 200,
            Sessions = 220,
            Views = 400,
            PerformanceScore = 1.00m, // 1.00
            LCP_ms = 1500
        };

        var data3 = new AnalyticsDataDto
        {
            Page = "/page3",
            Date = new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc),
            Users = 50,
            Sessions = 60,
            Views = 120,
            PerformanceScore = 0.90m, // 0.90
            LCP_ms = 1800
        };

        // Act
        await SaveAndAggregate(context, data1);
        await SaveAndAggregate(context, data2);
        await SaveAndAggregate(context, data3);

        // Assert
        var dailyStat = await context.DailyStats.FirstOrDefaultAsync();
        dailyStat.Should().NotBeNull();
        dailyStat!.AvgPerformance.Should().Be(0.80m); // (0.50 + 1.00 + 0.90) / 3 = 0.80
    }

    private async Task SaveAndAggregate(WebAnalyticsDbContext context, AnalyticsDataDto data)
    {
        // Note: In-memory database doesn't support transactions
        // In production, we use transactions for atomicity

        // Save raw data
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

        // Aggregate daily statistics
        var dateOnly = data.Date.Date;
        var dailyStat = await context.DailyStats.FirstOrDefaultAsync(ds =>
            ds.Date.Date == dateOnly
        );

        if (dailyStat == null)
        {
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
        }
        else
        {
            dailyStat.TotalUsers += data.Users;
            dailyStat.TotalSessions += data.Sessions;
            dailyStat.TotalViews += data.Views;

            var avgPerformance = await context
                .RawData.Where(r => r.Date.Date == dateOnly)
                .AverageAsync(r => r.PerformanceScore);

            dailyStat.AvgPerformance = avgPerformance;
            dailyStat.LastUpdatedAt = DateTime.UtcNow;
        }

        await context.SaveChangesAsync();
    }
}
