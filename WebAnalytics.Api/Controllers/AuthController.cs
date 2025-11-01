using Microsoft.AspNetCore.Mvc;
using Serilog;
using WebAnalytics.Api.Services;
using WebAnalytics.Shared.DTOs;

namespace WebAnalytics.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IUserService _userService;

    public AuthController(IUserService userService)
    {
        _userService = userService;
    }

    /// <summary>
    /// Register a new user
    /// </summary>
    [HttpPost("register")]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Register([FromBody] RegisterRequestDto request)
    {
        try
        {
            // Validate request
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return BadRequest(new { error = "Name is required" });
            }

            if (string.IsNullOrWhiteSpace(request.Email))
            {
                return BadRequest(new { error = "Email is required" });
            }

            if (string.IsNullOrWhiteSpace(request.Password))
            {
                return BadRequest(new { error = "Password is required" });
            }

            if (request.Password.Length < 6)
            {
                return BadRequest(new { error = "Password must be at least 6 characters" });
            }

            // Register user
            var response = await _userService.RegisterAsync(request);

            if (response == null)
            {
                return BadRequest(new { error = "Email already exists" });
            }

            Log.Information("User registered successfully: {Email}", request.Email);

            return Ok(response);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error in register endpoint");
            return StatusCode(500, new { error = "Internal server error", message = ex.Message });
        }
    }

    /// <summary>
    /// Login with email and password
    /// </summary>
    [HttpPost("login")]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Login([FromBody] LoginRequestDto request)
    {
        try
        {
            // Validate request
            if (string.IsNullOrWhiteSpace(request.Email))
            {
                return BadRequest(new { error = "Email is required" });
            }

            if (string.IsNullOrWhiteSpace(request.Password))
            {
                return BadRequest(new { error = "Password is required" });
            }

            // Authenticate user
            var response = await _userService.LoginAsync(request);

            if (response == null)
            {
                return Unauthorized(new { error = "Invalid email or password" });
            }

            Log.Information("User logged in successfully: {Email}", request.Email);

            return Ok(response);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error in login endpoint");
            return StatusCode(500, new { error = "Internal server error", message = ex.Message });
        }
    }
}
