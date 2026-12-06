using System.ComponentModel.DataAnnotations;
using Dawab.Application.DTOs.Cycles;
using Dawab.Domain.Enums;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Dawab.Web.ViewModels;

public class CreateCycleViewModel : IValidatableObject
{
    public Guid AnimalId { get; set; }

    [BindNever]
    public int AvailableSpace { get; set; }

    public List<AnimalDto> Animals { get; set; } = new();

    [Range(typeof(decimal), "0.1", "10000", ErrorMessage = "أدخل وزناً صحيحاً أكبر من صفر.")]
    public decimal InitialWeight { get; set; }

    [Range(typeof(decimal), "0.1", "10000", ErrorMessage = "أدخل وزناً مستهدفاً صحيحاً.")]
    public decimal TargetWeight { get; set; }

    [Range(1, 10000, ErrorMessage = "عدد الرؤوس يجب أن يكون بين 1 و10000.")]
    public int TotalHeads { get; set; } = 1;

    public List<string> AnimalRegistrationNumbers { get; set; } = new() { string.Empty };
    public List<int?> AnimalAgeMonths { get; set; } = new() { null };
    public List<AnimalGender?> AnimalGenders { get; set; } = new() { null };

    [Range(typeof(decimal), "1", "100000000", ErrorMessage = "أدخل تكلفة صحيحة للرأس.")]
    public decimal StartPricePerHead { get; set; }

    [Range(1, 3650, ErrorMessage = "مدة الدورة يجب أن تكون بين يوم و10 سنوات.")]
    public int ExpectedDurationDays { get; set; }

    [StringLength(2000, ErrorMessage = "الوصف طويل جداً.")]
    public string Description { get; set; } = string.Empty;

    public string? ImageUrl { get; set; }
    public bool IsBarnInsured { get; set; } = true;

    public List<FatteningStageDto> Stages { get; set; } = new();
    public List<string> VaccineNames { get; set; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (AnimalId == Guid.Empty)
        {
            yield return new ValidationResult("اختر نوع الحيوان من القائمة.", new[] { nameof(AnimalId) });
        }

        if (InitialWeight > 0 && TargetWeight > 0 && TargetWeight <= InitialWeight)
        {
            yield return new ValidationResult("الوزن المستهدف يجب أن يكون أكبر من الوزن الحالي.", new[] { nameof(TargetWeight) });
        }

        if (AnimalRegistrationNumbers == null || AnimalRegistrationNumbers.Count != TotalHeads)
        {
            yield return new ValidationResult("أدخل رقم التسجيل البيطري لكل رأس في الدورة.", new[] { nameof(AnimalRegistrationNumbers) });
        }
        else if (AnimalRegistrationNumbers.Any(number => !System.Text.RegularExpressions.Regex.IsMatch(number?.Trim() ?? string.Empty, @"^[A-Za-z0-9/-]{2,40}$")))
        {
            yield return new ValidationResult("أرقام التسجيل يجب أن تتكون من 2 إلى 40 حرفاً أو رقماً أو شرطة.", new[] { nameof(AnimalRegistrationNumbers) });
        }
        else if (AnimalRegistrationNumbers.Select(number => number.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != AnimalRegistrationNumbers.Count)
        {
            yield return new ValidationResult("لا يمكن تكرار رقم التسجيل البيطري في نفس الدورة.", new[] { nameof(AnimalRegistrationNumbers) });
        }

        if (AnimalAgeMonths == null || AnimalAgeMonths.Count != TotalHeads)
        {
            yield return new ValidationResult("أدخل عمر كل حيوان بالشهور.", new[] { nameof(AnimalAgeMonths) });
        }
        else if (AnimalAgeMonths.Any(age => age is null or < 1 or > 240))
        {
            yield return new ValidationResult("عمر كل حيوان يجب أن يكون بين شهر واحد و20 سنة.", new[] { nameof(AnimalAgeMonths) });
        }

        if (AnimalGenders == null || AnimalGenders.Count != TotalHeads || AnimalGenders.Any(gender => gender is null || !Enum.IsDefined(gender.Value)))
        {
            yield return new ValidationResult("اختر جنس كل حيوان: ذكر أو أنثى.", new[] { nameof(AnimalGenders) });
        }

        if (Stages?.Any(stage => stage != null
            && !string.IsNullOrWhiteSpace(stage.StageName)
            && (stage.StageName.Length > 100 || stage.FeedConcentrateKg < 0 || stage.RoughageKg < 0)) == true)
        {
            yield return new ValidationResult("تحقق من اسم المرحلة وكميات العلف (الاسم حتى 100 حرف والكميات غير سالبة).", new[] { nameof(Stages) });
        }
    }
}
