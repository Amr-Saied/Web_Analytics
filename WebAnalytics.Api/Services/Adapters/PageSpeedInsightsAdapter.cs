using System.Text.Json;
using WebAnalytics.Shared.DTOs;

namespace WebAnalytics.Api.Services.Adapters;

public class PageSpeedInsightsAdapter
{
    public PageSpeedInsightsDto ParseFromJson(string json)
    {
        var dto = JsonSerializer.Deserialize<PageSpeedInsightsDto>(
            json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        );

        if (dto == null)
        {
            throw new ArgumentException("Invalid PSI JSON format", nameof(json));
        }

        return dto;
    }
}
