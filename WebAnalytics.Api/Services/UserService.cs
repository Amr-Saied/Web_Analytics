using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using WebAnalytics.Shared.Data;
using WebAnalytics.Shared.DTOs;
using WebAnalytics.Shared.Entities;

namespace WebAnalytics.Api.Services;

public interface IUserService
{
    Task<AuthResponseDto?> RegisterAsync(RegisterRequestDto request);
    Task<AuthResponseDto?> LoginAsync(LoginRequestDto request);
}

public class UserService : IUserService
{
    private readonly WebAnalyticsDbContext _context;
    private readonly IConfiguration _configuration;

    public UserService(WebAnalyticsDbContext context, IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    /// <summary>
    /// Registers a new user with hashed password
    /// </summary>
    public async Task<AuthResponseDto?> RegisterAsync(RegisterRequestDto request)
    {
        try
        {
            // Check if email already exists
            var existingUser = await _context.Users.FirstOrDefaultAsync(u =>
                u.Email == request.Email
            );
            if (existingUser != null)
            {
                Log.Warning("Registration failed: Email {Email} already exists", request.Email);
                return null;
            }

            // Hash password with BCrypt (includes automatic salt generation)
            string passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);

            // Create new user
            var user = new User
            {
                Id = Guid.NewGuid(),
                Name = request.Name,
                Email = request.Email,
                PasswordHash = passwordHash,
                CreatedAt = DateTime.UtcNow
            };

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            Log.Information("User registered successfully: {Email}", user.Email);

            // Generate JWT token
            var token = GenerateJwtToken(user);
            var expiresAt = DateTime.UtcNow.AddHours(24);

            return new AuthResponseDto
            {
                Token = token,
                Email = user.Email,
                Name = user.Name,
                ExpiresAt = expiresAt
            };
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error during user registration: {Email}", request.Email);
            throw;
        }
    }

    /// <summary>
    /// Authenticates user and returns JWT token
    /// </summary>
    public async Task<AuthResponseDto?> LoginAsync(LoginRequestDto request)
    {
        try
        {
            // Find user by email
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == request.Email);
            if (user == null)
            {
                Log.Warning("Login failed: User not found with email {Email}", request.Email);
                return null;
            }

            // Verify password using BCrypt (extracts salt from hash automatically)
            bool isValidPassword = BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash);
            if (!isValidPassword)
            {
                Log.Warning("Login failed: Invalid password for {Email}", request.Email);
                return null;
            }

            Log.Information("User logged in successfully: {Email}", user.Email);

            // Generate JWT token
            var token = GenerateJwtToken(user);
            var expiresAt = DateTime.UtcNow.AddHours(24);

            return new AuthResponseDto
            {
                Token = token,
                Email = user.Email,
                Name = user.Name,
                ExpiresAt = expiresAt
            };
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error during user login: {Email}", request.Email);
            throw;
        }
    }

    /// <summary>
    /// Generates JWT token for authenticated user
    /// </summary>
    private string GenerateJwtToken(User user)
    {
        var jwtSettings = _configuration.GetSection("Jwt");
        var secretKey =
            jwtSettings["SecretKey"]
            ?? throw new InvalidOperationException("JWT SecretKey not configured");
        var issuer = jwtSettings["Issuer"] ?? "WebAnalyticsAPI";
        var audience = jwtSettings["Audience"] ?? "WebAnalyticsClient";

        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim(JwtRegisteredClaimNames.Name, user.Name),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(24),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
