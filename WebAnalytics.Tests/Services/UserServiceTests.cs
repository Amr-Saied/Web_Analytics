using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Moq;
using WebAnalytics.Api.Services;
using WebAnalytics.Shared.Data;
using WebAnalytics.Shared.DTOs;
using WebAnalytics.Shared.Entities;

namespace WebAnalytics.Tests.Services;

public class UserServiceTests
{
    private readonly WebAnalyticsDbContext _context;
    private readonly Mock<IConfiguration> _configurationMock;
    private readonly UserService _userService;

    public UserServiceTests()
    {
        // Setup in-memory database
        var options = new DbContextOptionsBuilder<WebAnalyticsDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new WebAnalyticsDbContext(options);

        // Setup configuration mock for JWT settings
        _configurationMock = new Mock<IConfiguration>();
        var jwtSectionMock = new Mock<IConfigurationSection>();
        jwtSectionMock
            .Setup(x => x["SecretKey"])
            .Returns("TestSecretKey_ThatIsAtLeast32CharactersLong!");
        jwtSectionMock.Setup(x => x["Issuer"]).Returns("TestIssuer");
        jwtSectionMock.Setup(x => x["Audience"]).Returns("TestAudience");

        _configurationMock.Setup(x => x.GetSection("Jwt")).Returns(jwtSectionMock.Object);

        _userService = new UserService(_context, _configurationMock.Object);
    }

    [Fact]
    public async Task RegisterAsync_ValidUser_ReturnsAuthResponse()
    {
        // Arrange
        var request = new RegisterRequestDto
        {
            Name = "Test User",
            Email = "test@example.com",
            Password = "password123"
        };

        // Act
        var result = await _userService.RegisterAsync(request);

        // Assert
        result.Should().NotBeNull();
        result!.Email.Should().Be("test@example.com");
        result.Name.Should().Be("Test User");
        result.Token.Should().NotBeNullOrEmpty();
        result.ExpiresAt.Should().BeCloseTo(DateTime.UtcNow.AddHours(24), TimeSpan.FromMinutes(1));

        // Verify user was saved to database
        var savedUser = await _context.Users.FirstOrDefaultAsync(u =>
            u.Email == "test@example.com"
        );
        savedUser.Should().NotBeNull();
        savedUser!.Name.Should().Be("Test User");
        savedUser.Email.Should().Be("test@example.com");

        // Verify password was hashed
        BCrypt.Net.BCrypt.Verify("password123", savedUser.PasswordHash).Should().BeTrue();
    }

    [Fact]
    public async Task RegisterAsync_DuplicateEmail_ReturnsNull()
    {
        // Arrange - Create existing user
        var existingUser = new User
        {
            Id = Guid.NewGuid(),
            Name = "Existing User",
            Email = "existing@example.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("password123"),
            CreatedAt = DateTime.UtcNow
        };
        _context.Users.Add(existingUser);
        await _context.SaveChangesAsync();

        var request = new RegisterRequestDto
        {
            Name = "New User",
            Email = "existing@example.com", // Duplicate email
            Password = "differentpassword"
        };

        // Act
        var result = await _userService.RegisterAsync(request);

        // Assert
        result.Should().BeNull();

        // Verify no new user was created
        var users = await _context
            .Users.Where(u => u.Email == "existing@example.com")
            .ToListAsync();
        users.Should().HaveCount(1);
        users.First().Name.Should().Be("Existing User");
    }

    [Fact]
    public async Task LoginAsync_ValidCredentials_ReturnsAuthResponse()
    {
        // Arrange - Create user in database
        var hashedPassword = BCrypt.Net.BCrypt.HashPassword("password123");
        var user = new User
        {
            Id = Guid.NewGuid(),
            Name = "Test User",
            Email = "test@example.com",
            PasswordHash = hashedPassword,
            CreatedAt = DateTime.UtcNow
        };
        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        var request = new LoginRequestDto { Email = "test@example.com", Password = "password123" };

        // Act
        var result = await _userService.LoginAsync(request);

        // Assert
        result.Should().NotBeNull();
        result!.Email.Should().Be("test@example.com");
        result.Name.Should().Be("Test User");
        result.Token.Should().NotBeNullOrEmpty();
        result.ExpiresAt.Should().BeCloseTo(DateTime.UtcNow.AddHours(24), TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task LoginAsync_InvalidEmail_ReturnsNull()
    {
        // Arrange
        var request = new LoginRequestDto
        {
            Email = "nonexistent@example.com",
            Password = "password123"
        };

        // Act
        var result = await _userService.LoginAsync(request);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public async Task LoginAsync_InvalidPassword_ReturnsNull()
    {
        // Arrange - Create user in database
        var hashedPassword = BCrypt.Net.BCrypt.HashPassword("correctpassword");
        var user = new User
        {
            Id = Guid.NewGuid(),
            Name = "Test User",
            Email = "test@example.com",
            PasswordHash = hashedPassword,
            CreatedAt = DateTime.UtcNow
        };
        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        var request = new LoginRequestDto
        {
            Email = "test@example.com",
            Password = "wrongpassword" // Wrong password
        };

        // Act
        var result = await _userService.LoginAsync(request);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public async Task RegisterAsync_MultipleUsers_AllRegistered()
    {
        // Arrange
        var request1 = new RegisterRequestDto
        {
            Name = "User 1",
            Email = "user1@example.com",
            Password = "password1"
        };

        var request2 = new RegisterRequestDto
        {
            Name = "User 2",
            Email = "user2@example.com",
            Password = "password2"
        };

        // Act
        var result1 = await _userService.RegisterAsync(request1);
        var result2 = await _userService.RegisterAsync(request2);

        // Assert
        result1.Should().NotBeNull();
        result2.Should().NotBeNull();

        var allUsers = await _context.Users.ToListAsync();
        allUsers.Should().HaveCount(2);
    }
}
