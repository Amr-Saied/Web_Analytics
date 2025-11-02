using FluentAssertions;
using WebAnalytics.Api.Services.Adapters;
using WebAnalytics.Shared.DTOs;

namespace WebAnalytics.Tests.Adapters;

public class GoogleAnalyticsAdapterTests
{
    private readonly GoogleAnalyticsAdapter _adapter;

    public GoogleAnalyticsAdapterTests()
    {
        _adapter = new GoogleAnalyticsAdapter();
    }

    [Fact]
    public void ParseFromJson_ValidJson_ReturnsCorrectDto()
    {
        // Arrange
        var json =
            @"{
            ""date"": ""2025-10-20T00:00:00Z"",
            ""page"": ""/home"",
            ""users"": 120,
            ""sessions"": 150,
            ""views"": 310
        }";

        // Act
        var result = _adapter.ParseFromJson(json);

        // Assert
        result.Should().NotBeNull();
        result.Date.Should().Be(new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc));
        result.Page.Should().Be("/home");
        result.Users.Should().Be(120);
        result.Sessions.Should().Be(150);
        result.Views.Should().Be(310);
    }

    [Fact]
    public void ParseFromJson_JsonWithCaseInsensitive_ReturnsCorrectDto()
    {
        // Arrange - Testing case insensitive property matching
        var json =
            @"{
            ""DATE"": ""2025-10-20T00:00:00Z"",
            ""PAGE"": ""/products"",
            ""USERS"": 200,
            ""SESSIONS"": 250,
            ""VIEWS"": 450
        }";

        // Act
        var result = _adapter.ParseFromJson(json);

        // Assert
        result.Should().NotBeNull();
        result.Date.Should().Be(new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc));
        result.Page.Should().Be("/products");
        result.Users.Should().Be(200);
        result.Sessions.Should().Be(250);
        result.Views.Should().Be(450);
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
}
