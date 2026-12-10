using Dawab.Application.DTOs.Cycles;
using Dawab.Domain.Entities;
using Dawab.Domain.Enums;
using Dawab.Infrastructure.Data;
using Dawab.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace Dawab.Tests;

public class AdminServiceTests
{
    [Fact]
    public async Task UpdateBreederCapacityAsync_RecalculatesAvailableSpaceFromOpenCycles()
    {
        await using var context = CreateContext();
        var breeder = CreateBreeder();
        context.Users.Add(breeder);
        context.BreederProfiles.Add(breeder.BreederProfile!);
        context.Cycles.AddRange(
            CreateCycle(breeder.Id, CycleStatus.Funding, 3),
            CreateCycle(breeder.Id, CycleStatus.Active, 2),
            CreateCycle(breeder.Id, CycleStatus.Completed, 4),
            CreateCycle(breeder.Id, CycleStatus.Rejected, 1),
            CreateCycle(breeder.Id, CycleStatus.Cancelled, 1));
        await context.SaveChangesAsync();
        var service = CreateService(context);

        var updated = await service.UpdateBreederCapacityAsync(breeder.Id, 12);

        Assert.True(updated);
        Assert.Equal(12, breeder.BreederProfile!.SpaceLimit);
        Assert.Equal(7, breeder.BreederProfile.AvailableSpace);
    }

    [Fact]
    public async Task UpdateBreederCapacityAsync_RejectsCapacityBelowOccupiedHeadsWithoutChangingProfile()
    {
        await using var context = CreateContext();
        var breeder = CreateBreeder();
        context.Users.Add(breeder);
        context.BreederProfiles.Add(breeder.BreederProfile!);
        context.Cycles.Add(CreateCycle(breeder.Id, CycleStatus.Funding, 4));
        await context.SaveChangesAsync();
        var service = CreateService(context);

        var updated = await service.UpdateBreederCapacityAsync(breeder.Id, 3);

        Assert.False(updated);
        Assert.Equal(10, breeder.BreederProfile!.SpaceLimit);
        Assert.Equal(10, breeder.BreederProfile.AvailableSpace);
    }

    [Fact]
    public async Task AddAnimalAsync_TrimsNameAndPersistsValidAnimal()
    {
        await using var context = CreateContext();
        var service = CreateService(context);

        var added = await service.AddAnimalAsync(CreateAnimalDto("  Cattle  "));

        var savedAnimal = await context.Animals.SingleAsync();
        Assert.True(added);
        Assert.Equal("Cattle", savedAnimal.Name);
        Assert.True(savedAnimal.IsActive);
        Assert.Equal(30m, savedAnimal.DefaultInitialWeight);
    }

    [Fact]
    public async Task AddAnimalAsync_RejectsDuplicateNamesIgnoringCase()
    {
        await using var context = CreateContext();
        context.Animals.Add(new Animal
        {
            Name = "Cattle",
            DefaultInitialWeight = 30m,
            DefaultTargetWeight = 60m,
            DefaultPricePerHead = 10_000m,
            DefaultDurationDays = 180,
            IsActive = true
        });
        await context.SaveChangesAsync();
        var service = CreateService(context);

        var added = await service.AddAnimalAsync(CreateAnimalDto(" cattle "));

        Assert.False(added);
        Assert.Single(await context.Animals.ToListAsync());
    }

    [Fact]
    public async Task UpdateAnimalAsync_UpdatesExistingAnimalAndTrimsName()
    {
        await using var context = CreateContext();
        var animal = new Animal
        {
            Id = Guid.NewGuid(),
            Name = "Old name",
            DefaultInitialWeight = 20m,
            DefaultTargetWeight = 40m,
            DefaultPricePerHead = 5_000m,
            DefaultDurationDays = 90,
            IsActive = true
        };
        context.Animals.Add(animal);
        await context.SaveChangesAsync();

        var dto = CreateAnimalDto("  New name  ");
        dto.Id = animal.Id;
        var updated = await CreateService(context).UpdateAnimalAsync(dto);

        Assert.True(updated);
        Assert.Equal("New name", animal.Name);
        Assert.Equal(30m, animal.DefaultInitialWeight);
        Assert.Equal(60m, animal.DefaultTargetWeight);
    }

    [Theory]
    [InlineData(0, 60, 10_000, 5, 180)]
    [InlineData(30, 30, 10_000, 5, 180)]
    [InlineData(30, 60, 0, 5, 180)]
    [InlineData(30, 60, 10_000, 101, 180)]
    [InlineData(30, 60, 10_000, 5, 0)]
    public async Task AddAnimalAsync_RejectsInvalidAnimalValues(
        decimal initialWeight, decimal targetWeight, decimal price, decimal insuranceRate, int duration)
    {
        await using var context = CreateContext();
        var dto = CreateAnimalDto("Cattle");
        dto.DefaultInitialWeight = initialWeight;
        dto.DefaultTargetWeight = targetWeight;
        dto.DefaultPricePerHead = price;
        dto.DefaultBarnInsuranceRate = insuranceRate;
        dto.DefaultDurationDays = duration;

        var added = await CreateService(context).AddAnimalAsync(dto);

        Assert.False(added);
        Assert.Empty(await context.Animals.ToListAsync());
    }

    [Fact]
    public async Task SetAnimalActiveAsync_ChangesExistingAnimalButReturnsFalseForMissingAnimal()
    {
        await using var context = CreateContext();
        var animal = new Animal
        {
            Id = Guid.NewGuid(),
            Name = "Cattle",
            DefaultInitialWeight = 30m,
            DefaultTargetWeight = 60m,
            DefaultPricePerHead = 10_000m,
            DefaultDurationDays = 180,
            IsActive = true
        };
        context.Animals.Add(animal);
        await context.SaveChangesAsync();
        var service = CreateService(context);

        var changed = await service.SetAnimalActiveAsync(animal.Id, false);
        var missing = await service.SetAnimalActiveAsync(Guid.NewGuid(), true);

        Assert.True(changed);
        Assert.False(animal.IsActive);
        Assert.False(missing);
    }

    [Fact]
    public async Task GetUserReviewAsync_MapsKycAndBreederDocuments()
    {
        await using var context = CreateContext();
        var user = CreateBreeder();
        user.KycDocument = new KycDocument
        {
            NationalId = "12345678901234",
            BankName = "Test bank",
            Iban = "EG000000000000000000000000000",
            IdCardFrontUrl = "private-uploads/kyc/front.jpg",
            IsVerified = true
        };
        user.BreederProfile!.FarmName = "Test farm";
        user.BreederProfile.CriminalRecordUrl = "private-uploads/kyc/criminal.pdf";
        context.Users.Add(user);
        context.KycDocuments.Add(user.KycDocument);
        context.BreederProfiles.Add(user.BreederProfile);
        await context.SaveChangesAsync();

        var review = await CreateService(context).GetUserReviewAsync(user.Id);

        Assert.NotNull(review);
        Assert.Equal(user.Id, review.Id);
        Assert.True(review.HasKycDocument);
        Assert.True(review.IsKycVerified);
        Assert.Equal("12345678901234", review.NationalId);
        Assert.Equal("private-uploads/kyc/front.jpg", review.IdCardFrontUrl);
        Assert.Equal("Test farm", review.FarmName);
        Assert.Equal("private-uploads/kyc/criminal.pdf", review.CriminalRecordUrl);
    }

    [Fact]
    public async Task UpdateBreederCapacityAsync_RejectsNegativeLimitAndUnknownBreeder()
    {
        await using var context = CreateContext();
        var breeder = CreateBreeder();
        context.Users.Add(breeder);
        context.BreederProfiles.Add(breeder.BreederProfile!);
        await context.SaveChangesAsync();
        var service = CreateService(context);

        var negative = await service.UpdateBreederCapacityAsync(breeder.Id, -1);
        var missing = await service.UpdateBreederCapacityAsync(Guid.NewGuid(), 5);

        Assert.False(negative);
        Assert.False(missing);
        Assert.Equal(10, breeder.BreederProfile!.SpaceLimit);
        Assert.Equal(10, breeder.BreederProfile.AvailableSpace);
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static AdminService CreateService(ApplicationDbContext context) => new(
        context,
        new CycleService(context),
        new InvestmentService(context),
        new InsuranceService(context),
        new SettlementService(context),
        new AuthService(context));

    private static User CreateBreeder() => new()
    {
        Id = Guid.NewGuid(),
        Name = "Test breeder",
        Phone = Guid.NewGuid().ToString("N"),
        PasswordHash = "hash",
        Role = UserRole.Breeder,
        Status = UserStatus.Active,
        BreederProfile = new BreederProfile { SpaceLimit = 10, AvailableSpace = 10 }
    };

    private static Cycle CreateCycle(Guid breederId, CycleStatus status, int heads) => new()
    {
        Id = Guid.NewGuid(),
        BreederId = breederId,
        AnimalType = "Cattle",
        ContractNumber = $"TEST-{Guid.NewGuid():N}",
        Status = status,
        TotalHeads = heads,
        AvailableHeads = heads
    };

    private static AnimalDto CreateAnimalDto(string name) => new()
    {
        Name = name,
        DefaultInitialWeight = 30m,
        DefaultTargetWeight = 60m,
        DefaultPricePerHead = 10_000m,
        DefaultDurationDays = 180,
        DefaultBarnInsuranceRate = 5m
    };
}
