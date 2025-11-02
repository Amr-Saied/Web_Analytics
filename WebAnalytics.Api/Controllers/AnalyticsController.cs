using Microsoft.AspNetCore.Mvc;
using Serilog;
using WebAnalytics.Api.Services;
using WebAnalytics.Api.Services.Adapters;
using WebAnalytics.Shared.DTOs;

namespace WebAnalytics.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AnalyticsController : ControllerBase
{
    private readonly GoogleAnalyticsAdapter _gaAdapter;
    private readonly PageSpeedInsightsAdapter _psiAdapter;
    private readonly AnalyticsDataCombiner _combiner;
    private readonly IRabbitMQPublisher _publisher;

    public AnalyticsController(
        GoogleAnalyticsAdapter gaAdapter,
        PageSpeedInsightsAdapter psiAdapter,
        AnalyticsDataCombiner combiner,
        IRabbitMQPublisher publisher
    )
    {
        _gaAdapter = gaAdapter;
        _psiAdapter = psiAdapter;
        _combiner = combiner;
        _publisher = publisher;
    }

    /// <summary>
    /// Ingests analytics data from GA and PSI JSON sources.
    /// Uses adapters to parse JSON, combines them, and publishes to RabbitMQ.
    /// </summary>
    /// <param name="request">Request containing GA and PSI JSON strings</param>
    /// <returns>202 Accepted if successful</returns>
    [HttpPost("ingest")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Ingest([FromBody] IngestRequestDto request)
    {
        try
        {
            // 1. Validate request
            if (request == null)
            {
                return BadRequest(new { error = "Request body cannot be null" });
            }

            if (string.IsNullOrWhiteSpace(request.GaDataJson))
            {
                return BadRequest(new { error = "GaDataJson is required" });
            }

            if (string.IsNullOrWhiteSpace(request.PsiDataJson))
            {
                return BadRequest(new { error = "PsiDataJson is required" });
            }

            // 2. Use GA Adapter to parse JSON → DTO
            GoogleAnalyticsDto gaDto;
            try
            {
                gaDto = _gaAdapter.ParseFromJson(request.GaDataJson);
                Log.Information(
                    "GA Adapter parsed: Page={Page}, Date={Date}, Users={Users}, Sessions={Sessions}, Views={Views}",
                    gaDto.Page,
                    gaDto.Date,
                    gaDto.Users,
                    gaDto.Sessions,
                    gaDto.Views
                );
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to parse GA JSON");
                return BadRequest(new { error = "Invalid GA JSON format", message = ex.Message });
            }

            // 3. Use PSI Adapter to parse JSON → DTO
            PageSpeedInsightsDto psiDto;
            try
            {
                psiDto = _psiAdapter.ParseFromJson(request.PsiDataJson);
                Log.Information(
                    "PSI Adapter parsed: Page={Page}, Date={Date}, PerformanceScore={Score}, LCP_ms={LCP}",
                    psiDto.Page,
                    psiDto.Date,
                    psiDto.PerformanceScore,
                    psiDto.LCP_ms
                );
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to parse PSI JSON");
                return BadRequest(new { error = "Invalid PSI JSON format", message = ex.Message });
            }

            // 4. Use Combiner to merge GA + PSI → Combined DTO
            AnalyticsDataDto combinedData;
            try
            {
                combinedData = _combiner.Combine(gaDto, psiDto);
                Log.Information(
                    "Combiner merged data: Page={Page}, Date={Date}",
                    combinedData.Page,
                    combinedData.Date
                );
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to combine GA and PSI data");
                return BadRequest(new { error = "Failed to combine data", message = ex.Message });
            }

            // 5. Publish combined data to RabbitMQ
            try
            {
                await _publisher.PublishAnalyticsDataAsync(combinedData);

                // Track successful message publication
                AnalyticsMetrics.MessagesPublishedTotal.WithLabels("success").Inc();

                Log.Information(
                    "Successfully published combined analytics data to RabbitMQ: Page={Page}, Date={Date}",
                    combinedData.Page,
                    combinedData.Date
                );
            }
            catch (Exception)
            {
                // Track failed message publication
                AnalyticsMetrics.MessagesPublishedTotal.WithLabels("failed").Inc();
                throw; // Re-throw to be caught by outer catch
            }

            return Accepted(new { message = "Analytics data ingested successfully", combinedData });
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error ingesting analytics data");
            return StatusCode(500, new { error = "Internal server error", message = ex.Message });
        }
    }
}
