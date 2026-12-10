using Dawab.Application.DTOs.Auth;
using Dawab.Domain.Enums;

namespace Dawab.Application.Common.Interfaces;

public interface IAuthService
{
    Task<AuthResponseDto> RegisterAsync(RegisterDto dto);
    Task<AuthResponseDto?> LoginAsync(LoginDto dto);
    Task<AuthResponseDto?> LoginWithGoogleAsync(string email, string name, string? profilePictureUrl);
    Task<AuthResponseDto> RegisterWithGoogleAsync(string email, string name, string phone, UserRole role, string? profilePictureUrl);
    Task<IReadOnlyList<string>> GetUserKycApprovalIssuesAsync(Guid userId);
    Task<bool> VerifyUserKycAsync(Guid userId, bool approve, string? reason = null);
    Task<bool> VerifyBreederPhysicalPapersAsync(Guid breederId, bool approve);
    string HashPassword(string password);
    bool VerifyPassword(string password, string passwordHash);
}
