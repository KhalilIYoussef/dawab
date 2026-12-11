using Dawab.Domain.Enums;

namespace Dawab.Mobile.Models;

public sealed class MobileAuthResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public string TokenType { get; set; } = "Bearer";
    public DateTime ExpiresAtUtc { get; set; }
    public MobileUser User { get; set; } = new();
}

public sealed class MobileUser
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public UserStatus Status { get; set; }
    public string? ProfilePictureUrl { get; set; }

    public string RoleLabel => Role switch
    {
        UserRole.Admin => "إدارة المنصة",
        UserRole.Breeder => "مربي",
        UserRole.Investor => "مستثمر",
        _ => "مستخدم"
    };

    public string StatusLabel => Status switch
    {
        UserStatus.Active => "الحساب مفعل",
        UserStatus.Pending => "الحساب قيد المراجعة",
        UserStatus.Rejected => "الحساب مرفوض",
        _ => "حالة الحساب غير معروفة"
    };
}
