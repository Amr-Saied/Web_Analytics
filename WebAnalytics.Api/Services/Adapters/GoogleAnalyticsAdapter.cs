using System.Text.Json;
using WebAnalytics.Shared.DTOs;

namespace WebAnalytics.Api.Services.Adapters;

public class GoogleAnalyticsAdapter
{
    public GoogleAnalyticsDto ParseFromJson(string json)
    {
        var dto = JsonSerializer.Deserialize<GoogleAnalyticsDto>(
            json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        );

        if (dto == null)
        {
            throw new ArgumentException("Invalid GA JSON format", nameof(json));
        }

        return dto;
    }
}
