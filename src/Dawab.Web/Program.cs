using Dawab.Application;
using Dawab.Infrastructure;
using Dawab.Infrastructure.Data;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Dawab.Application.Common.Interfaces;
using Dawab.Infrastructure.Services;
using Dawab.Web.Pipelines;
using Dawab.Web.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<ValidationActionFilter>();
});

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(2);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});
builder.Services.AddHttpContextAccessor();

var configuredJwtKey = builder.Configuration["Authentication:Jwt:SigningKey"];
var jwtSigningKey = !string.IsNullOrWhiteSpace(configuredJwtKey)
    && Encoding.UTF8.GetByteCount(configuredJwtKey) >= 32
        ? Encoding.UTF8.GetBytes(configuredJwtKey)
        : RandomNumberGenerator.GetBytes(64);
var jwtIssuer = builder.Configuration["Authentication:Jwt:Issuer"] ?? "Dawab.Api";
var jwtAudience = builder.Configuration["Authentication:Jwt:Audience"] ?? "Dawab.Mobile";
builder.Services.AddSingleton<IAccessTokenService, JwtAccessTokenService>();
builder.Services.AddAuthentication()
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(jwtSigningKey),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = System.Security.Claims.ClaimTypes.Name,
            RoleClaimType = System.Security.Claims.ClaimTypes.Role
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("mobile-auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            AutoReplenishment = true,
            PermitLimit = 20,
            QueueLimit = 0,
            Window = TimeSpan.FromMinutes(1)
        }));
    options.OnRejected = async (rejection, cancellationToken) =>
    {
        rejection.HttpContext.Response.ContentType = "application/problem+json";
        await rejection.HttpContext.Response.WriteAsJsonAsync(new Microsoft.AspNetCore.Mvc.ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title = "طلبات كثيرة خلال وقت قصير. انتظر قليلًا ثم حاول مرة أخرى."
        }, cancellationToken: cancellationToken);
    };
});

var googleClientId = builder.Configuration["Authentication:Google:ClientId"];
var googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"];
if (!string.IsNullOrWhiteSpace(googleClientId)
    && !string.IsNullOrWhiteSpace(googleClientSecret)
    && !googleClientId.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase))
{
    builder.Services
        .AddAuthentication()
        .AddCookie("GoogleCookie")
        .AddGoogle("Google", options =>
        {
            options.SignInScheme = "GoogleCookie";
            options.ClientId = googleClientId;
            options.ClientSecret = googleClientSecret;
        });
}

// Register Clean Architecture Application & Infrastructure
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

// Custom Middlewares Pipeline
app.UseMiddleware<GlobalExceptionHandlingMiddleware>();
app.UseMiddleware<RequestLoggingMiddleware>();

// Seed initial database
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await DbInitializer.SeedAsync(dbContext);
    var legacyDocumentMigration = scope.ServiceProvider.GetRequiredService<LegacyKycDocumentMigrationService>();
    await legacyDocumentMigration.MigrateAsync();
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.Use(async (context, next) =>
{
    var uploadSegments = context.Request.Path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries);
    if (uploadSegments is { Length: > 0 }
        && string.Equals(uploadSegments[0], "uploads", StringComparison.OrdinalIgnoreCase))
    {
        var isPublicUploadArea = uploadSegments.Length >= 2
            && (string.Equals(uploadSegments[1], "animals", StringComparison.OrdinalIgnoreCase)
                || string.Equals(uploadSegments[1], "receipts", StringComparison.OrdinalIgnoreCase)
                || string.Equals(uploadSegments[1], "profile-pictures", StringComparison.OrdinalIgnoreCase));
        var hasTraversalSegment = uploadSegments.Skip(2).Any(segment =>
        {
            var decodedSegment = Uri.UnescapeDataString(segment);
            return decodedSegment is "." or ".."
                || decodedSegment.Contains('/')
                || decodedSegment.Contains('\\');
        });

        if (!isPublicUploadArea || hasTraversalSegment)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
    }

    await next();
});
app.UseStaticFiles();

app.UseRouting();
app.UseRateLimiter();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
