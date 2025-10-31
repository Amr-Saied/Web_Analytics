namespace WebAnalytics.Shared.DTOs;

public class IngestRequestDto
{
    public string GaDataJson { get; set; } = string.Empty;
    public string PsiDataJson { get; set; } = string.Empty;
}
