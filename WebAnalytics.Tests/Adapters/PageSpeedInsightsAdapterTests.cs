using FluentAssertions;
using WebAnalytics.Api.Services.Adapters;
using WebAnalytics.Shared.DTOs;

namespace WebAnalytics.Tests.Adapters;

public class PageSpeedInsightsAdapterTests
{
    private readonly PageSpeedInsightsAdapter _adapter;

    public PageSpeedInsightsAdapterTests()
    {
        _adapter = new PageSpeedInsightsAdapter();
    }

    [Fact]
    public void ParseFromJson_ValidJson_ReturnsCorrectDto()
    {
        // Arrange
        var json =
            @"{
            ""date"": ""2025-10-20T00:00:00Z"",
            ""page"": ""/home"",
            ""performanceScore"": 0.92,
            ""lcp_ms"": 2100
        }";

        // Act
        var result = _adapter.ParseFromJson(json);

        // Assert
        result.Should().NotBeNull();
        result.Date.Should().Be(new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc));
        result.Page.Should().Be("/home");
        result.PerformanceScore.Should().Be(0.92m);
        result.LCP_ms.Should().Be(2100);
    }

    [Fact]
    public void ParseFromJson_JsonWithCaseInsensitive_ReturnsCorrectDto()
    {
        // Arrange - Testing case insensitive property matching
        var json =
            @"{
            ""DATE"": ""2025-10-20T00:00:00Z"",
            ""PAGE"": ""/products"",
            ""PERFORMANCESCORE"": 0.85,
            ""LCP_MS"": 2200
        }";

        // Act
        var result = _adapter.ParseFromJson(json);

        // Assert
        result.Should().NotBeNull();
        result.Date.Should().Be(new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc));
        result.Page.Should().Be("/products");
        result.PerformanceScore.Should().Be(0.85m);
        result.LCP_ms.Should().Be(2200);
    }

    [Fact]
    public void ParseFromJson_InvalidJson_ThrowsJsonException()
    {
        // Arrange
        var json = "invalid json string";

        // Act & Assert
        var act = () => _adapter.ParseFromJson(json);
        act.Should().Throw<System.Text.Json.JsonException>();
    }

    [Fact]
    public void ParseFromJson_NullJson_ThrowsArgumentException()
    {
        // Arrange
        string? json = null;

        // Act & Assert
        var act = () => _adapter.ParseFromJson(json!);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ParseFromJson_ZeroValues_ReturnsCorrectDto()
    {
        // Arrange - Testing edge case with zero values
        var json =
            @"{
            ""date"": ""2025-10-20T00:00:00Z"",
            ""page"": ""/home"",
            ""performanceScore"": 0.0,
            ""lcp_ms"": 0
        }";

        // Act
        var result = _adapter.ParseFromJson(json);

        // Assert
        result.Should().NotBeNull();
        result.PerformanceScore.Should().Be(0m);
        result.LCP_ms.Should().Be(0);
    }
}
