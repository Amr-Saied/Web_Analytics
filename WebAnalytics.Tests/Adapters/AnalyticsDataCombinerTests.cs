using FluentAssertions;
using WebAnalytics.Api.Services.Adapters;
using WebAnalytics.Shared.DTOs;

namespace WebAnalytics.Tests.Adapters;

public class AnalyticsDataCombinerTests
{
    private readonly AnalyticsDataCombiner _combiner;

    public AnalyticsDataCombinerTests()
    {
        _combiner = new AnalyticsDataCombiner();
    }

    [Fact]
    public void Combine_MatchingData_ReturnsCombinedDto()
    {
        // Arrange
        var gaData = new GoogleAnalyticsDto
        {
            Date = new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc),
            Page = "/home",
            Users = 120,
            Sessions = 150,
            Views = 310
        };

        var psiData = new PageSpeedInsightsDto
        {
            Date = new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc),
            Page = "/home",
            PerformanceScore = 0.92m,
            LCP_ms = 2100
        };

        // Act
        var result = _combiner.Combine(gaData, psiData);

        // Assert
        result.Should().NotBeNull();
        result.Page.Should().Be("/home");
        result.Date.Should().Be(new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc));
        result.Users.Should().Be(120);
        result.Sessions.Should().Be(150);
        result.Views.Should().Be(310);
        result.PerformanceScore.Should().Be(0.92m);
        result.LCP_ms.Should().Be(2100);
    }

    [Fact]
    public void Combine_DifferentDates_ThrowsArgumentException()
    {
        // Arrange
        var gaData = new GoogleAnalyticsDto
        {
            Date = new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc),
            Page = "/home",
            Users = 120,
            Sessions = 150,
            Views = 310
        };

        var psiData = new PageSpeedInsightsDto
        {
            Date = new DateTime(2025, 10, 21, 0, 0, 0, DateTimeKind.Utc), // Different date
            Page = "/home",
            PerformanceScore = 0.92m,
            LCP_ms = 2100
        };

        // Act & Assert
        var act = () => _combiner.Combine(gaData, psiData);
        act.Should()
            .Throw<ArgumentException>()
            .WithMessage("GA and PSI data must have matching Page and Date");
    }

    [Fact]
    public void Combine_DifferentPages_ThrowsArgumentException()
    {
        // Arrange
        var gaData = new GoogleAnalyticsDto
        {
            Date = new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc),
            Page = "/home",
            Users = 120,
            Sessions = 150,
            Views = 310
        };

        var psiData = new PageSpeedInsightsDto
        {
            Date = new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc),
            Page = "/products", // Different page
            PerformanceScore = 0.92m,
            LCP_ms = 2100
        };

        // Act & Assert
        var act = () => _combiner.Combine(gaData, psiData);
        act.Should()
            .Throw<ArgumentException>()
            .WithMessage("GA and PSI data must have matching Page and Date");
    }

    [Fact]
    public void Combine_ZeroValues_ReturnsCorrectCombinedDto()
    {
        // Arrange - Testing edge case with zero values
        var gaData = new GoogleAnalyticsDto
        {
            Date = new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc),
            Page = "/about",
            Users = 0,
            Sessions = 0,
            Views = 0
        };

        var psiData = new PageSpeedInsightsDto
        {
            Date = new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc),
            Page = "/about",
            PerformanceScore = 0m,
            LCP_ms = 0
        };

        // Act
        var result = _combiner.Combine(gaData, psiData);

        // Assert
        result.Should().NotBeNull();
        result.Users.Should().Be(0);
        result.Sessions.Should().Be(0);
        result.Views.Should().Be(0);
        result.PerformanceScore.Should().Be(0m);
        result.LCP_ms.Should().Be(0);
    }

    [Fact]
    public void Combine_LargeValues_ReturnsCorrectCombinedDto()
    {
        // Arrange - Testing edge case with large values
        var gaData = new GoogleAnalyticsDto
        {
            Date = new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc),
            Page = "/products",
            Users = int.MaxValue,
            Sessions = int.MaxValue,
            Views = int.MaxValue
        };

        var psiData = new PageSpeedInsightsDto
        {
            Date = new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc),
            Page = "/products",
            PerformanceScore = 1.0m,
            LCP_ms = int.MaxValue
        };

        // Act
        var result = _combiner.Combine(gaData, psiData);

        // Assert
        result.Should().NotBeNull();
        result.Users.Should().Be(int.MaxValue);
        result.Sessions.Should().Be(int.MaxValue);
        result.Views.Should().Be(int.MaxValue);
        result.PerformanceScore.Should().Be(1.0m);
        result.LCP_ms.Should().Be(int.MaxValue);
    }
}
