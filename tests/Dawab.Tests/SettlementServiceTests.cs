using Dawab.Application.DTOs.Settlements;
using Dawab.Domain.Entities;
using Dawab.Domain.Enums;
using Dawab.Infrastructure.Data;
using Dawab.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace Dawab.Tests;

public class SettlementServiceTests
{
    [Fact]
    public async Task SettleCycleAsync_DistributesRevenueAndPersistsSettlementDocuments()
    {
        await using var context = CreateContext();
        var firstInvestor = CreateInvestor("First investor");
        var secondInvestor = CreateInvestor("Second investor");
        var breeder = CreateBreeder();
        var cycle = CreateActiveCycle(breeder);
        cycle.Investments.Add(new Investment
        {
            InvestorId = firstInvestor.Id,
            Investor = firstInvestor,
            Amount = 2_000m,
            HeadsCount = 2,
            Status = InvestmentStatus.Approved
        });
        cycle.Investments.Add(new Investment
        {
            InvestorId = secondInvestor.Id,
            Investor = secondInvestor,
            Amount = 1_000m,
            HeadsCount = 1,
            Status = InvestmentStatus.Approved
        });
        context.Users.AddRange(firstInvestor, secondInvestor, breeder);
        context.Cycles.Add(cycle);
        await context.SaveChangesAsync();
        var service = new SettlementService(context);

        var result = await service.SettleCycleAsync(Guid.NewGuid(), new SettleCycleDto
        {
            CycleId = cycle.Id,
            FinalSalePrice = 4_000m,
            SaleReceiptFileUrl = "private-uploads/sale.pdf",
            FeedInvoiceFileUrl = "private-uploads/feed.pdf",
            Notes = "اكتملت الدورة"
        });

        var settlement = await context.CycleSettlements.Include(item => item.InvestorPayouts).SingleAsync();
        Assert.Equal(4_000m, result.TotalRevenue);
        Assert.Equal(3_000m, result.InitialFunding);
        Assert.Equal(1_000m, result.GrossProfit);
        Assert.Equal(25m, result.PlatformCommission);
        Assert.Equal(195m, result.BreederPayout);
        Assert.Equal(3_780m, result.TotalInvestorsPayout);
        Assert.Equal(CycleStatus.Completed, cycle.Status);
        Assert.Equal("private-uploads/sale.pdf", settlement.SaleReceiptFileUrl);
        Assert.Equal("private-uploads/feed.pdf", settlement.FeedInvoiceFileUrl);
        Assert.Equal(2, settlement.InvestorPayouts.Count);
        Assert.Equal(3_780m, settlement.InvestorPayouts.Sum(payout => payout.TotalPayout));
    }

    [Fact]
    public async Task SettleCycleAsync_WhenCycleIsNotActive_RejectsWithoutCreatingSettlement()
    {
        await using var context = CreateContext();
        var cycle = CreateActiveCycle(CreateBreeder());
        cycle.Status = CycleStatus.Funding;
        context.Cycles.Add(cycle);
        await context.SaveChangesAsync();
        var service = new SettlementService(context);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.SettleCycleAsync(
            Guid.NewGuid(),
            new SettleCycleDto { CycleId = cycle.Id, FinalSalePrice = 1_000m }));

        Assert.Equal("لا يمكن تسوية الدورة إلا إذا كانت نشطة ولم يسبق تسويتها.", exception.Message);
        Assert.Empty(await context.CycleSettlements.ToListAsync());
        Assert.Equal(CycleStatus.Funding, cycle.Status);
    }

    [Fact]
    public async Task SettleCycleAsync_RequiresBothSaleAndFeedInvoices()
    {
        await using var context = CreateContext();
        var cycle = CreateActiveCycle(CreateBreeder());
        context.Cycles.Add(cycle);
        await context.SaveChangesAsync();
        var service = new SettlementService(context);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.SettleCycleAsync(
            Guid.NewGuid(),
            new SettleCycleDto
            {
                CycleId = cycle.Id,
                FinalSalePrice = 1_000m,
                SaleReceiptFileUrl = "private-uploads/sale.pdf"
            }));

        Assert.Equal("ارفع صورة فاتورة الأعلاف قبل إغلاق الدورة.", exception.Message);
        Assert.Empty(await context.CycleSettlements.ToListAsync());
    }

    [Fact]
    public async Task MarkPayoutTransferredAsync_TrimsReferenceAndPreventsSecondTransfer()
    {
        await using var context = CreateContext();
        var payout = new SettlementInvestorPayout
        {
            SettlementId = Guid.NewGuid(),
            InvestmentId = Guid.NewGuid(),
            InvestorId = Guid.NewGuid(),
            CapitalReturned = 1_000m,
            TotalPayout = 1_000m
        };
        context.SettlementInvestorPayouts.Add(payout);
        await context.SaveChangesAsync();
        var service = new SettlementService(context);

        var transferred = await service.MarkPayoutTransferredAsync(payout.Id, "  BANK-REF-123  ");
        var transferredAgain = await service.MarkPayoutTransferredAsync(payout.Id, "BANK-REF-456");

        Assert.True(transferred);
        Assert.False(transferredAgain);
        Assert.Equal("BANK-REF-123", payout.TransferReference);
        Assert.NotNull(payout.TransferredAt);
    }

    [Fact]
    public async Task MarkPayoutTransferredAsync_RejectsBlankOrOverlongReferences()
    {
        await using var context = CreateContext();
        var service = new SettlementService(context);

        Assert.False(await service.MarkPayoutTransferredAsync(Guid.NewGuid(), "   "));
        Assert.False(await service.MarkPayoutTransferredAsync(Guid.NewGuid(), new string('x', 101)));
        Assert.Empty(await context.SettlementInvestorPayouts.ToListAsync());
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static User CreateInvestor(string name) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Phone = Guid.NewGuid().ToString("N"),
        PasswordHash = "test-hash",
        Role = UserRole.Investor,
        Status = UserStatus.Active
    };

    private static User CreateBreeder() => new()
    {
        Id = Guid.NewGuid(),
        Name = "Test breeder",
        Phone = Guid.NewGuid().ToString("N"),
        PasswordHash = "test-hash",
        Role = UserRole.Breeder,
        Status = UserStatus.Active
    };

    private static Cycle CreateActiveCycle(User breeder) => new()
    {
        Id = Guid.NewGuid(),
        BreederId = breeder.Id,
        Breeder = breeder,
        AnimalType = "Test cattle",
        TotalHeads = 3,
        AvailableHeads = 0,
        StartPricePerHead = 1_000m,
        FundingGoal = 3_000m,
        CurrentFunding = 3_000m,
        Status = CycleStatus.Active,
        ContractNumber = $"TEST-{Guid.NewGuid():N}"
    };
}
