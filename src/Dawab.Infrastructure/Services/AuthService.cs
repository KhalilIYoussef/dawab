using Dawab.Application.Common.Interfaces;
using Dawab.Application.DTOs.Auth;
using Dawab.Domain.Common;
using Dawab.Domain.Entities;
using Dawab.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Dawab.Infrastructure.Services;

public class AuthService : IAuthService
{
    private readonly IApplicationDbContext _context;

    public AuthService(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<AuthResponseDto> RegisterAsync(RegisterDto dto)
    {
        var existingUser = await _context.Users.AnyAsync(u => u.Phone == dto.Phone);
        if (existingUser)
        {
            throw new InvalidOperationException("رقم الهاتف مسجل بالفعل في النظام.");
        }

        var user = new User
        {
            Name = dto.Name,
            Phone = dto.Phone,
            Email = string.IsNullOrWhiteSpace(dto.Email) ? null : dto.Email.Trim().ToLowerInvariant(),
            PasswordHash = HashPassword(dto.Password),
            Role = dto.Role,
            Status = UserStatus.Pending // All new users start as Pending until KYC / Admin review
        };

        if (dto.Role == UserRole.Breeder)
        {
            user.BreederProfile = new BreederProfile
            {
                FarmName = dto.FarmName ?? $"مزرعة {dto.Name}",
                Governorate = dto.Governorate ?? "الشرقية",
                AvailableSpace = 10,
                SpaceLimit = 10
            };
        }

        if (!string.IsNullOrEmpty(dto.NationalId) || !string.IsNullOrEmpty(dto.Iban))
        {
            user.KycDocument = new KycDocument
            {
                NationalId = dto.NationalId,
                BankName = dto.BankName,
                Iban = dto.Iban,
                IsVerified = false
            };
        }

        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        return new AuthResponseDto
        {
            UserId = user.Id,
            Name = user.Name,
            Phone = user.Phone,
            Role = user.Role,
            Status = user.Status,
            Token = user.Id.ToString() // In full JWT setup, sign token here
        };
    }

    public async Task<AuthResponseDto?> LoginAsync(LoginDto dto)
    {
        var user = await _context.Users
            .Include(u => u.BreederProfile)
            .Include(u => u.KycDocument)
            .FirstOrDefaultAsync(u => u.Phone == dto.Phone);

        if (user == null || !VerifyPassword(dto.Password, user.PasswordHash))
        {
            return null;
        }

        return new AuthResponseDto
        {
            UserId = user.Id,
            Name = user.Name,
            Phone = user.Phone,
            Role = user.Role,
            Status = user.Status,
            ProfilePictureUrl = user.ProfilePictureUrl,
            Token = user.Id.ToString()
        };
    }

    public async Task<AuthResponseDto?> LoginWithGoogleAsync(string email, string name, string? profilePictureUrl)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var user = await _context.Users
            .Include(u => u.BreederProfile)
            .Include(u => u.KycDocument)
            .FirstOrDefaultAsync(u => u.Email != null && u.Email.ToLower() == normalizedEmail);

        if (user == null)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(profilePictureUrl))
        {
            user.ProfilePictureUrl = profilePictureUrl;
            await _context.SaveChangesAsync();
        }

        return new AuthResponseDto
        {
            UserId = user.Id,
            Name = user.Name,
            Phone = user.Phone,
            Role = user.Role,
            Status = user.Status,
            ProfilePictureUrl = user.ProfilePictureUrl,
            Token = user.Id.ToString()
        };
    }

    public async Task<AuthResponseDto> RegisterWithGoogleAsync(string email, string name, string phone, UserRole role, string? profilePictureUrl)
    {
        if (role != UserRole.Investor && role != UserRole.Breeder)
        {
            throw new InvalidOperationException("إنشاء حساب متاح للمستثمر أو المربي فقط.");
        }

        var normalizedEmail = email.Trim().ToLowerInvariant();
        if (await _context.Users.AnyAsync(user => user.Email != null && user.Email.ToLower() == normalizedEmail))
        {
            throw new InvalidOperationException("هذا البريد الإلكتروني مرتبط بحساب بالفعل. جرّب تسجيل الدخول.");
        }

        if (await _context.Users.AnyAsync(user => user.Phone == phone))
        {
            throw new InvalidOperationException("رقم الهاتف مسجل بالفعل في النظام.");
        }

        var user = new User
        {
            Name = name,
            Phone = phone,
            Email = normalizedEmail,
            PasswordHash = HashPassword(Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32))),
            Role = role,
            Status = UserStatus.Pending,
            ProfilePictureUrl = profilePictureUrl
        };

        if (role == UserRole.Breeder)
        {
            user.BreederProfile = new BreederProfile
            {
                FarmName = $"مزرعة {name}",
                Governorate = "الشرقية",
                AvailableSpace = 10,
                SpaceLimit = 10
            };
        }

        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        return new AuthResponseDto
        {
            UserId = user.Id,
            Name = user.Name,
            Phone = user.Phone,
            Role = user.Role,
            Status = user.Status,
            ProfilePictureUrl = user.ProfilePictureUrl,
            Token = user.Id.ToString()
        };
    }

    public async Task<IReadOnlyList<string>> GetUserKycApprovalIssuesAsync(Guid userId)
    {
        var user = await _context.Users
            .Include(item => item.KycDocument)
            .Include(item => item.BreederProfile)
            .FirstOrDefaultAsync(item => item.Id == userId);

        return user == null
            ? new[] { "المستخدم غير موجود." }
            : GetUserKycApprovalIssues(user);
    }

    public async Task<bool> VerifyUserKycAsync(Guid userId, bool approve, string? reason = null)
    {
        var user = await _context.Users
            .Include(u => u.KycDocument)
            .Include(u => u.BreederProfile)
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user == null) return false;

        if (approve && GetUserKycApprovalIssues(user).Count > 0)
        {
            return false;
        }

        user.Status = approve ? UserStatus.Active : UserStatus.Rejected;
        if (user.KycDocument != null)
        {
            user.KycDocument.IsVerified = approve;
            user.KycDocument.RejectionReason = approve ? null : reason;
            user.KycDocument.ReviewedAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync();
        return true;
    }

    private static List<string> GetUserKycApprovalIssues(User user)
    {
        if (user.Role != UserRole.Breeder)
        {
            return new List<string>();
        }

        var issues = new List<string>();
        var kyc = user.KycDocument;
        var profile = user.BreederProfile;

        if (kyc == null)
        {
            issues.Add("بيانات التحقق الرقمي غير مقدمة.");
        }
        if (profile == null)
        {
            issues.Add("ملف المربي غير موجود.");
        }
        if (!System.Text.RegularExpressions.Regex.IsMatch(kyc?.NationalId ?? string.Empty, @"^[0-9]{14}$"))
        {
            issues.Add("الرقم القومي يجب أن يتكون من 14 رقمًا.");
        }
        if (string.IsNullOrWhiteSpace(kyc?.IbanDocumentUrl))
        {
            issues.Add("مستند إثبات رقم IBAN غير مرفق.");
        }
        if (string.IsNullOrWhiteSpace(kyc?.IdCardFrontUrl))
        {
            issues.Add("صورة الوجه الأمامي للبطاقة غير مرفقة.");
        }
        if (string.IsNullOrWhiteSpace(kyc?.IdCardBackUrl))
        {
            issues.Add("صورة الوجه الخلفي للبطاقة غير مرفقة.");
        }
        if (string.IsNullOrWhiteSpace(profile?.CriminalRecordUrl))
        {
            issues.Add("الفيش الجنائي غير مرفق.");
        }
        if (string.IsNullOrWhiteSpace(profile?.FarmDocumentsUrl))
        {
            issues.Add("مستندات المزرعة غير مرفقة.");
        }
        if (string.IsNullOrWhiteSpace(profile?.AgriculturalCardUrl))
        {
            issues.Add("بطاقة الحيازة الزراعية غير مرفقة.");
        }
        if (string.IsNullOrWhiteSpace(profile?.ContractUrl))
        {
            issues.Add("عقد المزرعة غير مرفق.");
        }
        if (profile != null && !profile.PhysicalPapersSent)
        {
            issues.Add("لم يتم تأكيد إرسال الأوراق الورقية.");
        }
        if (profile != null && !profile.PhysicalPapersVerified)
        {
            issues.Add("الأوراق الورقية لم تُراجع وتُعتمد بعد.");
        }

        return issues;
    }

    public async Task<bool> VerifyBreederPhysicalPapersAsync(Guid breederId, bool approve)
    {
        var profile = await _context.BreederProfiles
            .Include(breederProfile => breederProfile.User)
                .ThenInclude(user => user.KycDocument)
            .FirstOrDefaultAsync(breederProfile => breederProfile.UserId == breederId);

        if (profile == null) return false;

        if (approve && (!profile.PhysicalPapersSent
            || string.IsNullOrWhiteSpace(profile.CriminalRecordUrl)
            || string.IsNullOrWhiteSpace(profile.FarmDocumentsUrl)
            || string.IsNullOrWhiteSpace(profile.AgriculturalCardUrl)
            || string.IsNullOrWhiteSpace(profile.ContractUrl)
            || string.IsNullOrWhiteSpace(profile.User.KycDocument?.IdCardFrontUrl)
            || string.IsNullOrWhiteSpace(profile.User.KycDocument?.IdCardBackUrl)))
        {
            return false;
        }

        profile.PhysicalPapersVerified = approve;
        if (approve)
        {
            profile.VerifiedAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync();
        return true;
    }

    public string HashPassword(string password)
    {
        return BCrypt.Net.BCrypt.HashPassword(password);
    }

    public bool VerifyPassword(string password, string passwordHash)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(password, passwordHash);
        }
        catch
        {
            return false;
        }
    }
}
