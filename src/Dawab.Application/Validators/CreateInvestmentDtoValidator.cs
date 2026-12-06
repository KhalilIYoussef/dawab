using Dawab.Application.DTOs.Investments;
using FluentValidation;

namespace Dawab.Application.Validators;

public class CreateInvestmentDtoValidator : AbstractValidator<CreateInvestmentDto>
{
    public CreateInvestmentDtoValidator()
    {
        RuleFor(x => x.CycleId)
            .NotEmpty().WithMessage("معرف الدورة مطلوب");

        RuleFor(x => x.Amount)
            .GreaterThan(0).WithMessage("أدخل مبلغاً صحيحاً للاستثمار.");
    }
}
