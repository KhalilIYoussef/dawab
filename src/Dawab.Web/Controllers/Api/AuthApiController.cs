using System.Security.Claims;
using Dawab.Application.Common.Interfaces;
using Dawab.Application.DTOs.Auth;
using Dawab.Domain.Enums;
using Dawab.Web.Models;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Dawab.Web.Controllers.Api;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthApiController(
    IAuthService authService,
    IAccessTokenService accessTokenService,
    IValidator<LoginDto> loginValidator,
    IValidator<RegisterDto> registerValidator) : ControllerBase
{
    [AllowAnonymous]
    [EnableRateLimiting("mobile-auth")]
    [HttpPost("login")]
    [ProducesResponseType<MobileAuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Login(LoginDto request, CancellationToken cancellationToken)
    {
        if (!accessTokenService.IsConfigured)
        {
            return JwtConfigurationUnavailable();
        }

        var validation = await loginValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(new ValidationProblemDetails(ToValidationDictionary(validation.Errors)));
        }

        var user = await authService.LoginAsync(request);
        if (user is null)
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "بيانات تسجيل الدخول غير صحيحة."
            });
        }

        return Ok(CreateResponse(user));
    }

    [AllowAnonymous]
    [EnableRateLimiting("mobile-auth")]
    [HttpPost("register")]
    [ProducesResponseType<MobileAuthResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Register(RegisterDto request, CancellationToken cancellationToken)
    {
        if (!accessTokenService.IsConfigured)
        {
            return JwtConfigurationUnavailable();
        }

        var validation = await registerValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(new ValidationProblemDetails(ToValidationDictionary(validation.Errors)));
        }

        if (request.Role is not (UserRole.Investor or UserRole.Breeder))
        {
            ModelState.AddModelError(nameof(request.Role), "إنشاء حساب متاح للمستثمر أو المربي فقط.");
            return BadRequest(new ValidationProblemDetails(ModelState));
        }

        try
        {
            var user = await authService.RegisterAsync(request);
            var response = CreateResponse(user);
            return CreatedAtAction(nameof(CurrentUser), null, response);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = exception.Message
            });
        }
    }

    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [HttpGet("me")]
    [ProducesResponseType<MobileUserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult CurrentUser()
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdValue, out var userId)
            || !Enum.TryParse<UserRole>(User.FindFirstValue(ClaimTypes.Role), out var role)
            || !Enum.TryParse<UserStatus>(User.FindFirstValue("user_status"), out var status))
        {
            return Unauthorized();
        }

        return Ok(new MobileUserResponse
        {
            Id = userId,
            Name = User.FindFirstValue(ClaimTypes.Name) ?? string.Empty,
            Phone = User.FindFirstValue(ClaimTypes.MobilePhone) ?? string.Empty,
            Role = role,
            Status = status,
            ProfilePictureUrl = User.FindFirstValue("profile_picture")
        });
    }

    private MobileAuthResponse CreateResponse(AuthResponseDto user)
    {
        var issuedToken = accessTokenService.IssueToken(user);
        return new MobileAuthResponse
        {
            AccessToken = issuedToken.AccessToken,
            ExpiresAtUtc = issuedToken.ExpiresAtUtc,
            User = new MobileUserResponse
            {
                Id = user.UserId,
                Name = user.Name,
                Phone = user.Phone,
                Role = user.Role,
                Status = user.Status,
                ProfilePictureUrl = user.ProfilePictureUrl
            }
        };
    }

    private IActionResult JwtConfigurationUnavailable() => StatusCode(
        StatusCodes.Status503ServiceUnavailable,
        new ProblemDetails
        {
            Status = StatusCodes.Status503ServiceUnavailable,
            Title = "تسجيل الدخول عبر التطبيق غير متاح حاليًا.",
            Detail = "على مسؤول الخادم ضبط Authentication:Jwt:SigningKey بمفتاح عشوائي لا يقل عن 32 بايت."
        });

    private static IDictionary<string, string[]> ToValidationDictionary(IEnumerable<FluentValidation.Results.ValidationFailure> failures) =>
        failures.GroupBy(failure => failure.PropertyName)
            .ToDictionary(group => group.Key, group => group.Select(failure => failure.ErrorMessage).ToArray());
}
