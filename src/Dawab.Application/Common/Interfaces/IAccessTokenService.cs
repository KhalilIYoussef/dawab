using Dawab.Application.DTOs.Auth;

namespace Dawab.Application.Common.Interfaces;

public interface IAccessTokenService
{
    bool IsConfigured { get; }
    IssuedAccessToken IssueToken(AuthResponseDto user);
}

public sealed record IssuedAccessToken(string AccessToken, DateTime ExpiresAtUtc);
