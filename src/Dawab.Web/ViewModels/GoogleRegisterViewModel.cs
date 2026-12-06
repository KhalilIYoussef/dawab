using Dawab.Domain.Enums;
using System.ComponentModel.DataAnnotations;

namespace Dawab.Web.ViewModels;

public class GoogleRegisterViewModel
{
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "رقم الهاتف مطلوب")]
    [RegularExpression(@"^01[0125][0-9]{8}$", ErrorMessage = "أدخل رقم هاتف مصري صحيحاً.")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "نوع الحساب مطلوب")]
    public UserRole Role { get; set; } = UserRole.Investor;
}
