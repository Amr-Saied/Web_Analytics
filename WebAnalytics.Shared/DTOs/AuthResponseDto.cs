namespace WebAnalytics.Shared.DTOs;

/// <summary>
/// Response DTO for authentication (login/register)
/// Contains JWT token and user information
/// </summary>
public class AuthResponseDto
{
    public string Token { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
}
