using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Dawab.Application.DTOs.Auth;
using Dawab.Application.Validators;
using Dawab.Domain.Entities;
using Dawab.Domain.Enums;
using Dawab.Infrastructure.Data;
using Dawab.Infrastructure.Services;
using Dawab.Web.Controllers.Api;
using Dawab.Web.Models;
using Dawab.Web.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace Dawab.Tests;

public class AuthApiControllerTests
{
    private const string SigningKey = "test-only-signing-key-with-at-least-32-bytes";

    [Fact]
    public async Task LoginAsync_WithValidCredentialsIssuesVerifiableJwtAndUserDetails()
    {
        await using var context = CreateContext();
        var user = CreateUser();
        user.PasswordHash = new AuthService(context).HashPassword("StrongPass1!");
        context.Users.Add(user);
        await context.SaveChangesAsync();
        var controller = CreateController(context, CreateTokenService());

        var result = await controller.Login(new LoginDto { Phone = user.Phone, Password = "StrongPass1!" }, CancellationToken.None);

        var response = Assert.IsType<MobileAuthResponse>(Assert.IsType<OkObjectResult>(result).Value);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(response.AccessToken);
        Assert.Equal(user.Id.ToString(), jwt.Subject);
        Assert.Equal(user.Id, response.User.Id);
        Assert.Equal(user.Role, response.User.Role);
        Assert.Equal("Bearer", response.TokenType);
        Assert.NotEqual(user.Id.ToString(), response.AccessToken);
        var principal = new JwtSecurityTokenHandler().ValidateToken(response.AccessToken,
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = "Dawab.Api",
                ValidateAudience = true,
                ValidAudience = "Dawab.Mobile",
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)),
                ValidateLifetime = true
            }, out _);
        Assert.Equal(user.Role.ToString(), principal.FindFirstValue(ClaimTypes.Role));
    }

    [Fact]
    public async Task LoginAsync_WithInvalidPasswordReturnsUnauthorized()
    {
        await using var context = CreateContext();
        var user = CreateUser();
        user.PasswordHash = new AuthService(context).HashPassword("StrongPass1!");
        context.Users.Add(user);
        await context.SaveChangesAsync();
        var controller = CreateController(context, CreateTokenService());

        var result = await controller.Login(new LoginDto { Phone = user.Phone, Password = "WrongPass1!" }, CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task RegisterAsync_ForInvestorCreatesPendingAccountAndReturnsBearerToken()
    {
        await using var context = CreateContext();
        var controller = CreateController(context, CreateTokenService());

        var result = await controller.Register(new RegisterDto
        {
            Name = "Test Investor",
            Phone = "01012345678",
            Password = "StrongPass1!",
            Role = UserRole.Investor
        }, CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result);
        var response = Assert.IsType<MobileAuthResponse>(created.Value);
        var savedUser = await context.Users.SingleAsync();
        Assert.Equal(nameof(AuthApiController.CurrentUser), created.ActionName);
        Assert.Equal(UserStatus.Pending, savedUser.Status);
        Assert.Equal(savedUser.Id, response.User.Id);
        Assert.True(new JwtSecurityTokenHandler().CanReadToken(response.AccessToken));
    }

    [Fact]
    public async Task RegisterAsync_RejectsAdminRoleWithoutCreatingAnAccount()
    {
        await using var context = CreateContext();
        var controller = CreateController(context, CreateTokenService());

        var result = await controller.Register(new RegisterDto
        {
            Name = "Test Admin",
            Phone = "01012345678",
            Password = "StrongPass1!",
            Role = UserRole.Admin
        }, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequest.StatusCode);
        Assert.Empty(await context.Users.ToListAsync());
    }

    [Fact]
    public async Task LoginAsync_WithoutSigningKeyReturnsServiceUnavailable()
    {
        await using var context = CreateContext();
        var controller = CreateController(context, new JwtAccessTokenService(new ConfigurationBuilder().Build()));

        var result = await controller.Login(new LoginDto(), CancellationToken.None);

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    [Fact]
    public void CurrentUserAsync_ReturnsIdentityAndRoleFromValidatedTokenClaims()
    {
        var controller = CreateController(CreateContext(), CreateTokenService());
        var userId = Guid.NewGuid();
        controller.ControllerContext.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Name, "Test Breeder"),
            new Claim(ClaimTypes.MobilePhone, "01012345678"),
            new Claim(ClaimTypes.Role, UserRole.Breeder.ToString()),
            new Claim("user_status", UserStatus.Pending.ToString())
        ], "Bearer"));

        var result = controller.CurrentUser();

        var user = Assert.IsType<MobileUserResponse>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal(userId, user.Id);
        Assert.Equal("Test Breeder", user.Name);
        Assert.Equal(UserRole.Breeder, user.Role);
        Assert.Equal(UserStatus.Pending, user.Status);
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static AuthApiController CreateController(ApplicationDbContext context, JwtAccessTokenService tokenService)
    {
        var controller = new AuthApiController(
            new AuthService(context),
            tokenService,
            new LoginDtoValidator(),
            new RegisterDtoValidator())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        return controller;
    }

    private static JwtAccessTokenService CreateTokenService() => new(new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:Jwt:SigningKey"] = SigningKey
        })
        .Build());

    private static User CreateUser() => new()
    {
        Id = Guid.NewGuid(),
        Name = "Test Investor",
        Phone = "01012345678",
        PasswordHash = "",
        Role = UserRole.Investor,
        Status = UserStatus.Active
    };
}
