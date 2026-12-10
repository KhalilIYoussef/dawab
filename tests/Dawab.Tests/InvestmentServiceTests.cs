using Dawab.Domain.Entities;
using Dawab.Domain.Enums;
using Dawab.Infrastructure.Data;
using Dawab.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace Dawab.Tests;

public class InvestmentServiceTests
{
    [Fact]
    public async Task CalculateFeesAsync_WithAnimalInsurance_IncludesBothFees()
    {
        var service = new InvestmentService(CreateContext());

        var result = await service.CalculateFeesAsync(10_000m, hasInsurance: true);

        Assert.Equal(250m, result.PlatformFee);
        Assert.Equal(300m, result.AnimalInsuranceFee);
        Assert.Equal(10_550m, result.TotalAmountToPay);
    }

    [Fact]
    public async Task CalculateFeesAsync_WithoutAnimalInsurance_OnlyIncludesPlatformFee()
    {
        var service = new InvestmentService(CreateContext());

        var result = await service.CalculateFeesAsync(100m, hasInsurance: false);

        Assert.Equal(2.5m, result.PlatformFee);
        Assert.Equal(0m, result.AnimalInsuranceFee);
        Assert.Equal(102.5m, result.TotalAmountToPay);
    }

    [Fact]
    public async Task CreateInvestmentAsync_WhenPendingRequestReservesAllRemainingHeads_RejectsNewRequest()
    {
        await using var context = CreateContext();
        var investor = CreateUser(UserRole.Investor, UserStatus.Active);
        var breeder = CreateUser(UserRole.Breeder, UserStatus.Active);
        var cycle = CreateFundingCycle(breeder, totalHeads: 2, availableHeads: 1, fundingGoal: 2_000m, currentFunding: 1_000m);
        context.Users.AddRange(investor, breeder);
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

        var service = new InvestmentService(context);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateInvestmentAsync(
            investor.Id,
            new Dawab.Application.DTOs.Investments.CreateInvestmentDto
            {
                CycleId = cycle.Id,
                Amount = 1_000m
            }));

        Assert.Contains("لم تعد هناك وحدات متاحة", exception.Message);
        Assert.Equal(1, await context.Investments.CountAsync());
    }

    [Fact]
    public async Task CreateInvestmentAsync_WhenCycleIsActive_RejectsInvestment()
    {
        await using var context = CreateContext();
        var investor = CreateUser(UserRole.Investor, UserStatus.Active);
        var breeder = CreateUser(UserRole.Breeder, UserStatus.Active);
        var cycle = CreateFundingCycle(breeder, totalHeads: 2, availableHeads: 2, fundingGoal: 2_000m, currentFunding: 0m);
        cycle.Status = CycleStatus.Active;
        context.Users.AddRange(investor, breeder);
        context.Cycles.Add(cycle);
        await context.SaveChangesAsync();

        var service = new InvestmentService(context);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateInvestmentAsync(
            investor.Id,
            new Dawab.Application.DTOs.Investments.CreateInvestmentDto
            {
                CycleId = cycle.Id,
                Amount = 1_000m
            }));

        Assert.Equal("الدورة غير متاحة للاستثمار حالياً.", exception.Message);
        Assert.Empty(await context.Investments.ToListAsync());
    }

    [Fact]
    public async Task CreateInvestmentAsync_WhenRequestFitsAvailableFunding_CreatesPendingInvestmentWithFees()
    {
        await using var context = CreateContext();
        var investor = CreateUser(UserRole.Investor, UserStatus.Active);
        var breeder = CreateUser(UserRole.Breeder, UserStatus.Active);
        var cycle = CreateFundingCycle(breeder, totalHeads: 2, availableHeads: 2, fundingGoal: 2_000m, currentFunding: 0m);
        context.Users.AddRange(investor, breeder);
        context.Cycles.Add(cycle);
        await context.SaveChangesAsync();

        var service = new InvestmentService(context);

        var result = await service.CreateInvestmentAsync(investor.Id, new Dawab.Application.DTOs.Investments.CreateInvestmentDto
        {
            CycleId = cycle.Id,
            Amount = 1_000m,
            HasAnimalInsurance = true
        });

        var savedInvestment = await context.Investments.SingleAsync();
        Assert.Equal(1_000m, result.Amount);
        Assert.Equal(1, result.HeadsCount);
        Assert.Equal(InvestmentStatus.PendingApproval, savedInvestment.Status);
        Assert.Equal(25m, savedInvestment.PlatformFee);
        Assert.Equal(30m, savedInvestment.AnimalInsuranceFee);
        Assert.Equal(1_055m, savedInvestment.TotalPaid);
    }

    [Fact]
    public async Task ApproveInvestmentAsync_UpdatesFundingAndCreatesOneContractPerHead()
    {
        await using var context = CreateContext();
        var investor = CreateUser(UserRole.Investor, UserStatus.Active);
        var breeder = CreateUser(UserRole.Breeder, UserStatus.Active);
        var cycle = CreateFundingCycle(breeder, totalHeads: 3, availableHeads: 3, fundingGoal: 3_000m, currentFunding: 0m);
        context.Users.AddRange(investor, breeder);
        context.Cycles.Add(cycle);
        var investment = new Investment
        {
            InvestorId = investor.Id,
            CycleId = cycle.Id,
            Amount = 2_000m,
            HeadsCount = 2,
            Status = InvestmentStatus.PendingApproval
        };
        context.Investments.Add(investment);
        await context.SaveChangesAsync();

        var service = new InvestmentService(context);

        var approved = await service.ApproveInvestmentAsync(investment.Id, Guid.NewGuid());

        Assert.True(approved);
        Assert.Equal(2_000m, cycle.CurrentFunding);
        Assert.Equal(1, cycle.AvailableHeads);
        Assert.Equal(2, await context.ContractHeads.CountAsync(contract => contract.InvestmentId == investment.Id));
        Assert.Equal(InvestmentStatus.Approved, investment.Status);
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static User CreateUser(UserRole role, UserStatus status) => new()
    {
        Id = Guid.NewGuid(),
        Name = $"Test {role}",
        Phone = Guid.NewGuid().ToString("N"),
        PasswordHash = "test-hash",
        Role = role,
        Status = status
    };

    private static Cycle CreateFundingCycle(User breeder, int totalHeads, int availableHeads, decimal fundingGoal, decimal currentFunding) => new()
    {
        Id = Guid.NewGuid(),
        BreederId = breeder.Id,
        Breeder = breeder,
        AnimalType = "Test cattle",
        TotalHeads = totalHeads,
        AvailableHeads = availableHeads,
        StartPricePerHead = 1_000m,
        FundingGoal = fundingGoal,
        CurrentFunding = currentFunding,
        Status = CycleStatus.Funding,
        ContractNumber = $"TEST-{Guid.NewGuid():N}"
    };
}
