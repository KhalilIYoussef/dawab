using Dawab.Domain.Enums;

namespace Dawab.Web.Models;

public sealed class MobileAuthResponse
{
    public string AccessToken { get; init; } = string.Empty;
    public string TokenType { get; init; } = "Bearer";
    public DateTime ExpiresAtUtc { get; init; }
    public MobileUserResponse User { get; init; } = new();
}

public sealed class MobileUserResponse
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public UserRole Role { get; init; }
    public UserStatus Status { get; init; }
    public string? ProfilePictureUrl { get; init; }
}
