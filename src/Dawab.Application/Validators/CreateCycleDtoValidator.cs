using Dawab.Application.DTOs.Cycles;
using Dawab.Domain.Enums;
using FluentValidation;

namespace Dawab.Application.Validators;

public class CreateCycleDtoValidator : AbstractValidator<CreateCycleDto>
{
    public CreateCycleDtoValidator()
    {
        RuleFor(x => x.AnimalId)
            .NotEmpty().WithMessage("نوع الحيوان مطلوب");

        RuleFor(x => x.TotalHeads)
            .InclusiveBetween(1, 10000).WithMessage("عدد الرؤوس يجب أن يكون بين 1 و10000.");

        RuleFor(x => x.AnimalRegistrationNumbers)
            .Must((dto, numbers) => numbers != null && numbers.Count == dto.TotalHeads)
            .WithMessage("أدخل رقم التسجيل البيطري لكل رأس في الدورة.");
        RuleForEach(x => x.AnimalRegistrationNumbers)
            .Matches(@"^[A-Za-z0-9/-]{2,40}$")
            .WithMessage("رقم التسجيل يجب أن يتكون من 2 إلى 40 حرفاً أو رقماً أو شرطة.");
        RuleFor(x => x.AnimalRegistrationNumbers)
            .Must(numbers => numbers == null || numbers.Select(number => number.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() == numbers.Count)
            .WithMessage("لا يمكن تكرار رقم التسجيل البيطري في نفس الدورة.");

        RuleFor(x => x.AnimalAgeMonths)
            .Must((dto, ages) => ages != null && ages.Count == dto.TotalHeads && ages.All(age => age is >= 1 and <= 240))
            .WithMessage("أدخل عمر كل حيوان بالشهور بين شهر واحد و20 سنة.");

        RuleFor(x => x.AnimalGenders)
            .Must((dto, genders) => genders != null
                && genders.Count == dto.TotalHeads
                && genders.All(gender => gender.HasValue && Enum.IsDefined(gender.Value)))
            .WithMessage("اختر جنس كل حيوان: ذكر أو أنثى.");

        RuleFor(x => x.InitialWeight)
            .GreaterThan(0).WithMessage("الوزن الابتدائي يجب أن يكون أكبر من الصفر");

        RuleFor(x => x.TargetWeight)
            .GreaterThan(x => x.InitialWeight).WithMessage("الوزن المستهدف يجب أن يكون أكبر من الوزن الابتدائي");

        RuleFor(x => x.StartPricePerHead)
            .GreaterThan(0).WithMessage("تكلفة الرأس يجب أن تكون أكبر من الصفر");

        RuleFor(x => x.ExpectedDurationDays)
            .InclusiveBetween(1, 3650).WithMessage("مدة الدورة يجب أن تكون بين يوم و10 سنوات");

        RuleFor(x => x.ContractDocumentUrls)
            .Must(urls => urls is { Count: >= 1 and <= 8 })
            .WithMessage("ارفع صور صفحات العقد الموقّع.");

        RuleFor(x => x.Description)
            .MaximumLength(2000).WithMessage("الوصف لا يجب أن يتجاوز 2000 حرف");
    }
}
