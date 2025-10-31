using WebAnalytics.Shared.DTOs;

namespace WebAnalytics.Api.Services.Adapters;

public class AnalyticsDataCombiner
{
    public AnalyticsDataDto Combine(GoogleAnalyticsDto gaData, PageSpeedInsightsDto psiData)
    {
        // Validate that GA and PSI data match
        if (gaData.Page != psiData.Page || gaData.Date != psiData.Date)
        {
            throw new ArgumentException("GA and PSI data must have matching Page and Date");
        }

        return new AnalyticsDataDto
        {
            Page = gaData.Page,
            Date = gaData.Date,
            Users = gaData.Users,
            Sessions = gaData.Sessions,
            Views = gaData.Views,
            PerformanceScore = psiData.PerformanceScore,
            LCP_ms = psiData.LCP_ms
        };
    }
}
