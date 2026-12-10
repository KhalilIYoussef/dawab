using Dawab.Application.Common.Interfaces;
using Dawab.Application.DTOs.Cycles;
using Dawab.Application.DTOs.Dashboard;
using Dawab.Application.DTOs.Insurance;
using Dawab.Application.DTOs.Investments;
using Dawab.Domain.Enums;
using Dawab.Infrastructure.Services;

namespace Dawab.Tests;

public class HomeServiceTests
{
    [Fact]
    public async Task GetHomeDataAsync_FeaturesOnlyFundraisingCyclesAndAggregatesDashboardTotals()
    {
        var cycles = new List<CycleDto>
        {
            CreateCycle(CycleStatus.Funding, Guid.NewGuid(), remaining: 1_000m),
            CreateCycle(CycleStatus.Active, Guid.NewGuid(), remaining: 2_000m),
            CreateCycle(CycleStatus.Funding, Guid.NewGuid(), remaining: 0m),
            CreateCycle(CycleStatus.Funding, Guid.NewGuid(), remaining: 500m),
            CreateCycle(CycleStatus.Funding, Guid.NewGuid(), remaining: 700m)
        };
        var investments = new List<InvestmentDto>
        {
            new() { Amount = 2_000m, Status = InvestmentStatus.Approved },
            new() { Amount = 500m, Status = InvestmentStatus.PendingApproval },
            new() { Amount = 1_000m, Status = InvestmentStatus.Approved }
        };
        var insurance = new InsuranceFundSummaryDto { TotalFundBalance = 800m };
        var cycleService = new StubCycleService(cycles);
        var investmentService = new StubInvestmentService(investments);
        var insuranceService = new StubInsuranceService(insurance);
        var service = new HomeService(cycleService, insuranceService, investmentService);

        var dashboard = await service.GetHomeDataAsync();

        Assert.Equal(5, dashboard.TotalCyclesCount);
        Assert.Equal(1, dashboard.ActiveBreederCount);
        Assert.Equal(3, dashboard.FeaturedCycles.Count);
        Assert.Equal(new[] { cycles[0].Id, cycles[3].Id, cycles[4].Id }, dashboard.FeaturedCycles.Select(cycle => cycle.Id));
        Assert.Equal(3_000m, dashboard.TotalInvestedAmount);
        Assert.Same(insurance, dashboard.InsuranceSummary);
        Assert.Equal(1, cycleService.Calls);
        Assert.Equal(1, investmentService.Calls);
        Assert.Equal(1, insuranceService.Calls);
    }

    private static CycleDto CreateCycle(CycleStatus status, Guid breederId, decimal remaining) => new()
    {
        Id = Guid.NewGuid(),
        BreederId = breederId,
        Status = status,
        FundingGoal = remaining,
        CurrentFunding = 0m
    };

    private sealed class StubCycleService(List<CycleDto> cycles) : ICycleService
    {
        public int Calls { get; private set; }
        public Task<List<CycleDto>> GetAllCyclesAsync(CycleStatus? status = null)
        {
            Calls++;
            return Task.FromResult(cycles);
        }
        public Task<List<AnimalDto>> GetAvailableAnimalsAsync() => throw new NotImplementedException();
        public Task<List<CycleDto>> GetBreederCyclesAsync(Guid breederId) => throw new NotImplementedException();
        public Task<CycleDto?> GetCycleByIdAsync(Guid id) => throw new NotImplementedException();
        public Task<CycleDto> CreateCycleAsync(Guid breederId, CreateCycleDto dto) => throw new NotImplementedException();
        public Task<bool> ApproveCycleAsync(Guid cycleId, Guid adminId) => throw new NotImplementedException();
        public Task<bool> StartProductionAsync(Guid cycleId) => throw new NotImplementedException();
        public Task<bool> RejectCycleAsync(Guid cycleId, Guid adminId, string? reason) => throw new NotImplementedException();
    }

    private sealed class StubInvestmentService(List<InvestmentDto> investments) : IInvestmentService
    {
        public int Calls { get; private set; }
        public Task<List<InvestmentDto>> GetAllInvestmentsAsync()
        {
            Calls++;
            return Task.FromResult(investments);
        }
        public Task<FeeCalculationDto> CalculateFeesAsync(decimal amount, bool hasInsurance) => throw new NotImplementedException();
        public Task<InvestmentDto> CreateInvestmentAsync(Guid investorId, CreateInvestmentDto dto) => throw new NotImplementedException();
        public Task<bool> ApproveInvestmentAsync(Guid investmentId, Guid adminId) => throw new NotImplementedException();
        public Task<bool> RejectInvestmentAsync(Guid investmentId, Guid adminId, string? reason) => throw new NotImplementedException();
        public Task<List<InvestmentDto>> GetInvestorPortfolioAsync(Guid investorId) => throw new NotImplementedException();
    }

    private sealed class StubInsuranceService(InsuranceFundSummaryDto summary) : IInsuranceService
    {
        public int Calls { get; private set; }
        public Task<InsuranceFundSummaryDto> GetFundSummaryAsync()
        {
            Calls++;
            return Task.FromResult(summary);
        }
        public Task<InsuranceClaimDto> FileClaimAsync(Guid claimantId, CreateClaimDto dto) => throw new NotImplementedException();
        public Task<bool> ReviewClaimAsync(Guid claimId, Guid adminId, bool approve, decimal approvedAmount, string? notes) => throw new NotImplementedException();
        public Task<List<InsuranceClaimDto>> GetAllClaimsAsync() => throw new NotImplementedException();
    }
}
