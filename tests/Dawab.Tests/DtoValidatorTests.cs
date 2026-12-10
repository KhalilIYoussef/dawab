using Dawab.Application.DTOs.Auth;
using Dawab.Application.DTOs.Cycles;
using Dawab.Application.DTOs.Insurance;
using Dawab.Application.DTOs.Investments;
using Dawab.Application.DTOs.Settlements;
using Dawab.Application.Validators;
using Dawab.Domain.Enums;

namespace Dawab.Tests;

public class DtoValidatorTests
{
    [Fact]
    public void RegisterDtoValidator_AcceptsValidEgyptianPhoneAndStrongPassword()
    {
        var result = new RegisterDtoValidator().Validate(new RegisterDto
        {
            Name = "Test User",
            Phone = "01012345678",
            Password = "StrongPass1!"
        });

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("0101234567")]
    [InlineData("02012345678")]
    [InlineData("")]
    public void RegisterDtoValidator_RejectsInvalidPhone(string phone)
    {
        var result = new RegisterDtoValidator().Validate(new RegisterDto
        {
            Name = "Test User",
            Phone = phone,
            Password = "StrongPass1!"
        });

        Assert.Contains(result.Errors, error => error.PropertyName == nameof(RegisterDto.Phone));
    }

    [Fact]
    public void RegisterDtoValidator_RequiresAllPasswordCharacterClasses()
    {
        var result = new RegisterDtoValidator().Validate(new RegisterDto
        {
            Name = "Test User",
            Phone = "01012345678",
            Password = "weakpassword"
        });

        Assert.Contains(result.Errors, error => error.PropertyName == nameof(RegisterDto.Password));
        Assert.True(result.Errors.Count(error => error.PropertyName == nameof(RegisterDto.Password)) >= 3);
    }

    [Fact]
    public void LoginDtoValidator_RejectsMissingPasswordAndMalformedPhone()
    {
        var result = new LoginDtoValidator().Validate(new LoginDto
        {
            Phone = "123",
            Password = ""
        });

        Assert.Contains(result.Errors, error => error.PropertyName == nameof(LoginDto.Phone));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(LoginDto.Password));
    }

    [Fact]
    public void CreateInvestmentDtoValidator_RequiresCycleAndPositiveAmount()
    {
        var result = new CreateInvestmentDtoValidator().Validate(new CreateInvestmentDto
        {
            Amount = 0
        });

        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateInvestmentDto.CycleId));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateInvestmentDto.Amount));
    }

    [Fact]
    public void SettleCycleDtoValidator_RequiresCycleAndPositiveSalePrice()
    {
        var result = new SettleCycleDtoValidator().Validate(new SettleCycleDto
        {
            FinalSalePrice = 0
        });

        Assert.Contains(result.Errors, error => error.PropertyName == nameof(SettleCycleDto.CycleId));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(SettleCycleDto.FinalSalePrice));
    }

    [Fact]
    public void CreateClaimDtoValidator_RequiresPolicyTypeAndDescriptionAndPositiveAmount()
    {
        var result = new CreateClaimDtoValidator().Validate(new CreateClaimDto
        {
            ClaimAmount = 0
        });

        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateClaimDto.PolicyId));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateClaimDto.IncidentType));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateClaimDto.Description));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateClaimDto.ClaimAmount));
    }

    [Fact]
    public void CreateCycleDtoValidator_AcceptsCompleteCycleRegistration()
    {
        var result = new CreateCycleDtoValidator().Validate(new CreateCycleDto
        {
            AnimalId = Guid.NewGuid(),
            TotalHeads = 1,
            AnimalRegistrationNumbers = new List<string> { "REG-1" },
            AnimalAgeMonths = new List<int?> { 18 },
            AnimalGenders = new List<AnimalGender?> { AnimalGender.Female },
            InitialWeight = 30m,
            TargetWeight = 60m,
            StartPricePerHead = 10_000m,
            ExpectedDurationDays = 180,
            ContractDocumentUrls = new List<string> { "private-uploads/contract/page-1.jpg" }
        });

        Assert.True(result.IsValid);
    }

    [Fact]
    public void CreateCycleDtoValidator_RejectsDuplicateRegistrationAndIncompleteAnimalDetails()
    {
        var result = new CreateCycleDtoValidator().Validate(new CreateCycleDto
        {
            AnimalId = Guid.NewGuid(),
            TotalHeads = 2,
            AnimalRegistrationNumbers = new List<string> { "REG-1", " reg-1 " },
            AnimalAgeMonths = new List<int?> { 18 },
            AnimalGenders = new List<AnimalGender?> { (AnimalGender)99, AnimalGender.Male },
            InitialWeight = 30m,
            TargetWeight = 25m,
            StartPricePerHead = 0,
            ExpectedDurationDays = 0,
            ContractDocumentUrls = new List<string>()
        });

        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateCycleDto.AnimalRegistrationNumbers));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateCycleDto.AnimalAgeMonths));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateCycleDto.AnimalGenders));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateCycleDto.TargetWeight));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateCycleDto.StartPricePerHead));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateCycleDto.ContractDocumentUrls));
    }

    [Fact]
    public void CreateCycleLogDtoValidator_RequiresCycleAndPositiveWeightWhenProvided()
    {
        var result = new CreateCycleLogDtoValidator().Validate(new Dawab.Application.DTOs.CycleLogs.CreateCycleLogDto
        {
            CurrentWeight = 0
        });

        Assert.Contains(result.Errors, error => error.PropertyName == nameof(Dawab.Application.DTOs.CycleLogs.CreateCycleLogDto.CycleId));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(Dawab.Application.DTOs.CycleLogs.CreateCycleLogDto.CurrentWeight));
    }
}
