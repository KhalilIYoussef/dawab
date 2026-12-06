using Dawab.Domain.Enums;
using System.ComponentModel.DataAnnotations;

namespace Dawab.Web.ViewModels;

public class RegisterViewModel
{
    [Required(ErrorMessage = "الاسم بالكامل مطلوب")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "الاسم يجب أن يكون من 3 إلى 100 حرف.")]
    public string Name { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "البريد الإلكتروني غير صالح.")]
    [StringLength(254, ErrorMessage = "البريد الإلكتروني طويل جداً.")]
    public string? Email { get; set; }

    [Required(ErrorMessage = "رقم الهاتف مطلوب")]
    [RegularExpression(@"^01[0125][0-9]{8}$", ErrorMessage = "أدخل رقم هاتف مصري صحيحاً.")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "كلمة المرور مطلوبة")]
    [StringLength(128, MinimumLength = 10, ErrorMessage = "كلمة المرور يجب ألا تقل عن 10 أحرف.")]
    [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*[0-9])(?=.*[^a-zA-Z0-9]).{10,128}$", ErrorMessage = "كلمة المرور يجب أن تحتوي على حرف كبير وصغير ورقم ورمز خاص.")]
    public string Password { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.Investor;
    public string? Governorate { get; set; }
    public string? FarmName { get; set; }
    public string? NationalId { get; set; }
    public string? BankName { get; set; }
    public string? Iban { get; set; }
}
