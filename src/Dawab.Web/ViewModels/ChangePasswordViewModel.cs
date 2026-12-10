using System.ComponentModel.DataAnnotations;

namespace Dawab.Web.ViewModels;

public class ChangePasswordViewModel
{
    [Required(ErrorMessage = "أدخل كلمة المرور الحالية.")]
    [StringLength(128, ErrorMessage = "كلمة المرور طويلة جداً.")]
    [Display(Name = "كلمة المرور الحالية")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "أدخل كلمة المرور الجديدة.")]
    [StringLength(128, MinimumLength = 10, ErrorMessage = "كلمة المرور يجب ألا تقل عن 10 أحرف.")]
    [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*[0-9])(?=.*[^a-zA-Z0-9]).{10,128}$", ErrorMessage = "يجب أن تحتوي كلمة المرور على حرف كبير وصغير ورقم ورمز خاص.")]
    [Display(Name = "كلمة المرور الجديدة")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "أعد كتابة كلمة المرور الجديدة.")]
    [Compare(nameof(NewPassword), ErrorMessage = "كلمتا المرور غير متطابقتين.")]
    [Display(Name = "تأكيد كلمة المرور الجديدة")]
    public string ConfirmNewPassword { get; set; } = string.Empty;
}
