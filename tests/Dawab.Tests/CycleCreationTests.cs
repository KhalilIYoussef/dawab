using Dawab.Application.DTOs.Cycles;
using Dawab.Domain.Entities;
using Dawab.Domain.Enums;
using Dawab.Infrastructure.Data;
using Dawab.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace Dawab.Tests;

public class CycleCreationTests
{
    [Fact]
    public async Task CreateCycleAsync_CreatesPendingCycleAndReservesBreederCapacity()
    {
        await using var context = CreateContext();
        var breeder = CreateBreeder(availableSpace: 5);
        var animal = CreateAnimal(insuranceRate: 10m);
        context.Users.Add(breeder);
        context.BreederProfiles.Add(breeder.BreederProfile!);
        context.Animals.Add(animal);
        await context.SaveChangesAsync();
        var service = new CycleService(context);

        var result = await service.CreateCycleAsync(breeder.Id, CreateDto(animal.Id, 2, isBarnInsured: true));

        var savedCycle = await context.Cycles
            .Include(cycle => cycle.AnimalRegistrations)
            .Include(cycle => cycle.ContractDocuments)
            .Include(cycle => cycle.VaccinePlans)
            .SingleAsync();
        Assert.Equal(CycleStatus.Pending, savedCycle.Status);
        Assert.Equal(2, savedCycle.TotalHeads);
        Assert.Equal(2, savedCycle.AvailableHeads);
        Assert.Equal(3, breeder.BreederProfile!.AvailableSpace);
        Assert.Equal(20_000m, savedCycle.FundingGoal);
        Assert.Equal(2_000m, savedCycle.BarnInsuranceCost);
        Assert.Equal(2, savedCycle.AnimalRegistrations.Count);
        Assert.Equal(1, savedCycle.ContractDocuments.Count);
        Assert.Equal("لقاح دوري", Assert.Single(savedCycle.VaccinePlans).VaccineName);
        Assert.Equal("Test cattle", result.AnimalType);
    }

    [Fact]
    public async Task CreateCycleAsync_RejectsInvalidOrDuplicateAnimalRegistrationNumbers()
    {
        await using var context = CreateContext();
        var breeder = CreateBreeder(availableSpace: 5);
        var animal = CreateAnimal();
        context.Users.Add(breeder);
        context.BreederProfiles.Add(breeder.BreederProfile!);
        context.Animals.Add(animal);
        await context.SaveChangesAsync();
        var service = new CycleService(context);
        var dto = CreateDto(animal.Id, 2, isBarnInsured: false);
        dto.AnimalRegistrationNumbers = new List<string> { "REG-1", "reg-1" };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateCycleAsync(breeder.Id, dto));

        Assert.Equal("بيانات الدورة أو أرقام التسجيل البيطري غير مكتملة أو غير صحيحة.", exception.Message);
        Assert.Empty(await context.Cycles.ToListAsync());
        Assert.Equal(5, breeder.BreederProfile!.AvailableSpace);
    }

    [Fact]
    public async Task CreateCycleAsync_RejectsRegistrationNumbersAlreadyUsedByAnotherCycle()
    {
        await using var context = CreateContext();
        var breeder = CreateBreeder(availableSpace: 5);
        var animal = CreateAnimal();
        var existingCycle = new Cycle
        {
            Id = Guid.NewGuid(),
            BreederId = breeder.Id,
            Breeder = breeder,
            AnimalType = "Existing cattle",
            ContractNumber = "EXISTING-CYCLE",
            AnimalRegistrations = { new CycleAnimalRegistration { RegistrationNumber = "REG-1" } }
        };
        context.Users.Add(breeder);
        context.BreederProfiles.Add(breeder.BreederProfile!);
        context.Animals.Add(animal);
        context.Cycles.Add(existingCycle);
        await context.SaveChangesAsync();
        var service = new CycleService(context);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateCycleAsync(
            breeder.Id,
            CreateDto(animal.Id, 1, isBarnInsured: false)));

        Assert.Equal("أحد أرقام التسجيل البيطري مستخدم بالفعل في دورة أخرى.", exception.Message);
        Assert.Single(await context.Cycles.ToListAsync());
        Assert.Equal(5, breeder.BreederProfile!.AvailableSpace);
    }

    [Fact]
    public async Task CreateCycleAsync_RejectsWhenBreederCapacityIsInsufficient()
    {
        await using var context = CreateContext();
        var breeder = CreateBreeder(availableSpace: 1);
        var animal = CreateAnimal();
        context.Users.Add(breeder);
        context.BreederProfiles.Add(breeder.BreederProfile!);
        context.Animals.Add(animal);
        await context.SaveChangesAsync();
        var service = new CycleService(context);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateCycleAsync(
            breeder.Id,
            CreateDto(animal.Id, 2, isBarnInsured: false)));

        Assert.Contains("عدد الرؤوس يتجاوز السعة المتاحة للمربي", exception.Message);
        Assert.Empty(await context.Cycles.ToListAsync());
        Assert.Equal(1, breeder.BreederProfile!.AvailableSpace);
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new TestApplicationDbContext(options);
    }

    private sealed class TestApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : ApplicationDbContext(options)
    {
        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            foreach (var entry in ChangeTracker.Entries<Cycle>().Where(entry => entry.State == EntityState.Added))
            {
                if (string.IsNullOrWhiteSpace(entry.Entity.ContractNumber))
                {
                    entry.Entity.ContractNumber = $"TEST-{Guid.NewGuid():N}";
                }
            }

            return base.SaveChangesAsync(cancellationToken);
        }
    }

    private static User CreateBreeder(int availableSpace) => new()
    {
        Id = Guid.NewGuid(),
        Name = "Test breeder",
        Phone = Guid.NewGuid().ToString("N"),
        PasswordHash = "hash",
        Role = UserRole.Breeder,
        Status = UserStatus.Active,
        BreederProfile = new BreederProfile
        {
            AvailableSpace = availableSpace,
            SpaceLimit = 10
        }
    };

    private static Animal CreateAnimal(decimal insuranceRate = 0m) => new()
    {
        Id = Guid.NewGuid(),
        Name = "Test cattle",
        DefaultInitialWeight = 30m,
        DefaultTargetWeight = 60m,
        DefaultPricePerHead = 10_000m,
        DefaultBarnInsuranceRate = insuranceRate,
        DefaultDurationDays = 180,
        IsActive = true
    };

    private static CreateCycleDto CreateDto(Guid animalId, int heads, bool isBarnInsured) => new()
    {
        AnimalId = animalId,
        AnimalType = "Test cattle",
        TotalHeads = heads,
        InitialWeight = 30m,
        TargetWeight = 60m,
        StartPricePerHead = 10_000m,
        ExpectedDurationDays = 180,
        IsBarnInsured = isBarnInsured,
        AnimalRegistrationNumbers = Enumerable.Range(1, heads).Select(index => $"REG-{index}").ToList(),
        AnimalAgeMonths = Enumerable.Repeat<int?>(18, heads).ToList(),
        AnimalGenders = Enumerable.Repeat<AnimalGender?>(AnimalGender.Female, heads).ToList(),
        ContractDocumentUrls = new List<string> { "private-uploads/contract/page-1.jpg" },
        VaccineNames = new List<string> { "لقاح دوري" }
    };
}
