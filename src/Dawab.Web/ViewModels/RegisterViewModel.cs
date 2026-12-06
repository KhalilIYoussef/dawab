using Dawab.Domain.Enums;
using System.ComponentModel.DataAnnotations;

namespace Dawab.Web.ViewModels;

public class RegisterViewModel
{
    [Required(ErrorMessage = "الاسم بالكامل مطلوب")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "الاسم يجب أن يكون من 3 إلى 100 حرف.")]
    [RegularExpression(@"^[\u0600-\u06FFa-zA-Z\s\.'-]+$", ErrorMessage = "الاسم يحتوي على رموز غير مسموح بها.")]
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

    [Required(ErrorMessage = "نوع الحساب مطلوب")]
    public UserRole Role { get; set; } = UserRole.Investor;

    [StringLength(50, ErrorMessage = "اسم المحافظة طويل جداً.")]
    [RegularExpression(@"^[\u0600-\u06FFa-zA-Z\s-]+$", ErrorMessage = "اسم المحافظة يحتوي على رموز غير مسموح بها.")]
    public string? Governorate { get; set; }

    [StringLength(120, ErrorMessage = "اسم المزرعة يجب ألا يتجاوز 120 حرفاً.")]
    [RegularExpression(@"^[\u0600-\u06FFa-zA-Z0-9\s\.'&/-]+$", ErrorMessage = "اسم المزرعة يحتوي على رموز غير مسموح بها.")]
    public string? FarmName { get; set; }

    [StringLength(14, MinimumLength = 14, ErrorMessage = "الرقم القومي يجب أن يتكون من 14 رقماً.")]
    [RegularExpression(@"^[23][0-9]{13}$", ErrorMessage = "الرقم القومي المصري غير صالح.")]
    public string? NationalId { get; set; }

    [StringLength(100, ErrorMessage = "اسم البنك طويل جداً.")]
    [RegularExpression(@"^[\u0600-\u06FFa-zA-Z\s&.-]+$", ErrorMessage = "اسم البنك يحتوي على رموز غير مسموح بها.")]
    public string? BankName { get; set; }

    [StringLength(34, MinimumLength = 15, ErrorMessage = "رقم الآيبان (IBAN) غير صالح.")]
    [RegularExpression(@"^[A-Z]{2}[0-9]{2}[A-Z0-9]{11,30}$", ErrorMessage = "صيغة رقم الآيبان (IBAN) غير صحيحة.")]
    public string? Iban { get; set; }
}