using System.ComponentModel.DataAnnotations;

namespace Dawab.Web.ViewModels;

public class LoginViewModel
{
    [Required(ErrorMessage = "يرجى إدخال رقم الهاتف")]
    [RegularExpression(@"^01[0125][0-9]{8}$", ErrorMessage = "أدخل رقم هاتف مصري صحيحاً.")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "يرجى إدخال كلمة المرور")]
    [StringLength(128, ErrorMessage = "كلمة المرور طويلة جداً.")]
    public string Password { get; set; } = string.Empty;
}
