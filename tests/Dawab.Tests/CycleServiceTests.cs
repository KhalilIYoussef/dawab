using Dawab.Domain.Entities;
using Dawab.Domain.Enums;
using Dawab.Infrastructure.Data;
using Dawab.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace Dawab.Tests;

public class CycleServiceTests
{
    [Fact]
    public async Task ApproveCycleAsync_RequiresAtLeastOneContractDocument()
    {
        await using var context = CreateContext();
        var breeder = CreateBreeder();
        var cycle = CreateCycle(breeder);
        context.Users.Add(breeder);
        context.Cycles.Add(cycle);
        await context.SaveChangesAsync();

        var service = new CycleService(context);

        var approved = await service.ApproveCycleAsync(cycle.Id, Guid.NewGuid());

        Assert.False(approved);
        Assert.Equal(CycleStatus.Pending, cycle.Status);
    }

    [Fact]
    public async Task ApproveCycleAsync_WithContractDocument_OpensCycleForFunding()
    {
        await using var context = CreateContext();
        var breeder = CreateBreeder();
        var cycle = CreateCycle(breeder);
        cycle.ContractDocuments.Add(new CycleContractDocument
        {
            CycleId = cycle.Id,
            PageNumber = 1,
            FileUrl = "private-uploads/cycle-contract/page-1.jpg"
        });
        context.Users.Add(breeder);
        context.Cycles.Add(cycle);
        await context.SaveChangesAsync();

        var service = new CycleService(context);

        var approved = await service.ApproveCycleAsync(cycle.Id, Guid.NewGuid());

        Assert.True(approved);
        Assert.Equal(CycleStatus.Funding, cycle.Status);
    }

    [Fact]
    public async Task RejectCycleAsync_RestoresBreederCapacityAndPersistsReason()
    {
        await using var context = CreateContext();
        var breeder = CreateBreeder();
        var profile = new BreederProfile
        {
            UserId = breeder.Id,
            User = breeder,
            SpaceLimit = 10,
            AvailableSpace = 2
        };
        breeder.BreederProfile = profile;
        var cycle = CreateCycle(breeder);
        cycle.TotalHeads = 3;
        context.Users.Add(breeder);
        context.BreederProfiles.Add(profile);
        context.Cycles.Add(cycle);
        await context.SaveChangesAsync();

        var service = new CycleService(context);

        var rejected = await service.RejectCycleAsync(cycle.Id, Guid.NewGuid(), "عقد المزرعة غير واضح");

        Assert.True(rejected);
        Assert.Equal(CycleStatus.Rejected, cycle.Status);
        Assert.Equal("عقد المزرعة غير واضح", cycle.AdminNote);
        Assert.Equal(5, profile.AvailableSpace);
    }

    [Fact]
    public async Task StartProductionAsync_DoesNotStartWhileInvestmentIsPendingApproval()
    {
        await using var context = CreateContext();
        var breeder = CreateBreeder();
        var investor = new User
        {
            Id = Guid.NewGuid(),
            Name = "Test investor",
            Phone = Guid.NewGuid().ToString("N"),
            PasswordHash = "test-hash",
            Role = UserRole.Investor,
            Status = UserStatus.Active
        };
        var cycle = CreateCycle(breeder);
        cycle.Status = CycleStatus.Funding;
        cycle.FundingGoal = 1_000m;
        cycle.CurrentFunding = 1_000m;
        context.Users.AddRange(breeder, investor);
        context.Cycles.Add(cycle);
        context.Investments.Add(new Investment
        {
            InvestorId = investor.Id,
            CycleId = cycle.Id,
            Amount = 1_000m,
            HeadsCount = 1,
            Status = InvestmentStatus.PendingApproval
        });
        await context.SaveChangesAsync();

        var service = new CycleService(context);

        var started = await service.StartProductionAsync(cycle.Id);

        Assert.False(started);
        Assert.Equal(CycleStatus.Funding, cycle.Status);
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static User CreateBreeder()
    {
        return new User
        {
            Id = Guid.NewGuid(),
            Name = "Test breeder",
            Phone = Guid.NewGuid().ToString("N"),
            PasswordHash = "test-hash",
            Role = UserRole.Breeder,
            Status = UserStatus.Active
        };
    }

    private static Cycle CreateCycle(User breeder)
    {
        return new Cycle
        {
            Id = Guid.NewGuid(),
            BreederId = breeder.Id,
            Breeder = breeder,
            AnimalType = "Test cattle",
            TotalHeads = 1,
            AvailableHeads = 1,
            StartPricePerHead = 1_000m,
            FundingGoal = 1_000m,
            CurrentFunding = 0m,
            ExpectedDurationDays = 90,
            Status = CycleStatus.Pending,
            ContractNumber = $"TEST-{Guid.NewGuid():N}"
        };
    }
}
