namespace WebAnalytics.Shared.DTOs;

/// <summary>
/// Request DTO for user login
/// </summary>
public class LoginRequestDto
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
