using Dawab.Application.Common.Interfaces;
using Dawab.Application.DTOs.Ai;
using Dawab.Application.DTOs.CycleLogs;
using Dawab.Application.DTOs.Cycles;
using Dawab.Domain.Entities;
using Dawab.Domain.Enums;
using Dawab.Infrastructure.Data;
using Dawab.Web.Controllers;
using Dawab.Web.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;

namespace Dawab.Tests;

public class CyclesControllerTests
{
    [Fact]
    public async Task IndexAsync_FiltersBySearchAndSubtractsPendingInvestmentReservations()
    {
        await using var context = CreateContext();
        var breederId = Guid.NewGuid();
        var matchingCycle = CreateCycleDto(breederId, "Cattle", "Dairy herd", "Farm A");
        matchingCycle.FundingGoal = 10_000m;
        matchingCycle.CurrentFunding = 2_000m;
        matchingCycle.AvailableHeads = 3;
        matchingCycle.StartPricePerHead = 1_000m;
        var otherCycle = CreateCycleDto(breederId, "Sheep", "Wool production", "Farm B");
        var investorId = Guid.NewGuid();
        context.Investments.Add(new Investment
        {
            InvestorId = investorId,
            CycleId = matchingCycle.Id,
            Amount = 1_000m,
            HeadsCount = 1,
            Status = InvestmentStatus.PendingApproval
        });
        await context.SaveChangesAsync();
        var cycleService = new StubCycleService(matchingCycle, otherCycle);
        var controller = CreateController(context, cycleService);

        var result = await controller.Index("  CATTLE  ");

        var model = Assert.IsType<CyclesListViewModel>(Assert.IsType<ViewResult>(result).Model);
        var cycle = Assert.Single(model.Cycles);
        Assert.Equal(matchingCycle.Id, cycle.Id);
        Assert.Equal(2_000m, cycle.AvailableInvestmentAmount);
        Assert.Equal("  CATTLE  ", model.SearchTerm);
        Assert.Equal(CycleStatus.Funding, cycleService.RequestedStatus);
    }

    [Fact]
    public async Task IndexAsync_WithNoCyclesReturnsEmptyListWithoutQueryingInvestments()
    {
        await using var context = CreateContext();
        var controller = CreateController(context, new StubCycleService());

        var result = await controller.Index(null);

        var model = Assert.IsType<CyclesListViewModel>(Assert.IsType<ViewResult>(result).Model);
        Assert.Empty(model.Cycles);
    }

    [Fact]
    public async Task DetailsAsync_HidesPendingCycleFromUnauthenticatedVisitor()
    {
        await using var context = CreateContext();
        var cycle = CreateCycleDto(Guid.NewGuid(), "Cattle", "Pending cycle", "Farm A");
        cycle.Status = CycleStatus.Pending;
        var monitoring = new StubMonitoringService();
        var controller = CreateController(context, new StubCycleService(cycle), monitoring: monitoring);

        var result = await controller.Details(cycle.Id);

        Assert.IsType<NotFoundResult>(result);
        Assert.Equal(0, monitoring.TimelineRequests);
    }

    [Fact]
    public async Task DetailsAsync_AdminCanViewPendingCycleAndBreederReviewInformation()
    {
        await using var context = CreateContext();
        var breeder = CreateBreeder();
        breeder.KycDocument = new KycDocument { UserId = breeder.Id, IsVerified = true };
        breeder.BreederProfile = new BreederProfile
        {
            UserId = breeder.Id,
            FarmName = "Green Farm",
            PhysicalPapersVerified = true,
            AvailableSpace = 4,
            SpaceLimit = 8
        };
        context.Users.Add(breeder);
        await context.SaveChangesAsync();
        var cycle = CreateCycleDto(breeder.Id, "Cattle", "Pending cycle", "Farm A");
        cycle.Status = CycleStatus.Pending;
        var controller = CreateController(context, new StubCycleService(cycle), userId: Guid.NewGuid(), role: UserRole.Admin);

        var result = await controller.Details(cycle.Id);

        var model = Assert.IsType<CycleDetailsViewModel>(Assert.IsType<ViewResult>(result).Model);
        Assert.True(model.IsAdmin);
        Assert.True(model.BreederKycVerified);
        Assert.True(model.BreederPhysicalPapersVerified);
        Assert.Equal("Green Farm", model.BreederFarmName);
        Assert.Equal(breeder.Phone, model.BreederPhone);
        Assert.Equal(4, model.BreederAvailableSpace);
        Assert.Equal(8, model.BreederSpaceLimit);
    }

    [Fact]
    public async Task DetailsAsync_AllowsSaleReceiptDownloadOnlyForApprovedInvestor()
    {
        await using var context = CreateContext();
        var investor = CreateBreeder(UserRole.Investor);
        var cycle = CreateCycle(Guid.NewGuid());
        context.Users.Add(investor);
        context.Cycles.Add(cycle);
        context.Investments.Add(new Investment
        {
            InvestorId = investor.Id,
            CycleId = cycle.Id,
            Amount = 1_000m,
            Status = InvestmentStatus.PendingApproval
        });
        await context.SaveChangesAsync();
        var dto = CreateCycleDto(cycle.BreederId, "Cattle", "Completed cycle", "Farm A");
        dto.Id = cycle.Id;
        dto.Status = CycleStatus.Completed;
        dto.SaleReceiptAvailable = true;
        var controller = CreateController(context, new StubCycleService(dto), userId: investor.Id, role: UserRole.Investor);

        var result = await controller.Details(cycle.Id);

        var model = Assert.IsType<CycleDetailsViewModel>(Assert.IsType<ViewResult>(result).Model);
        Assert.False(model.CanDownloadSaleReceipt);
    }

    [Fact]
    public async Task DownloadContractPageAsync_RequiresSessionAndCycleOwnership()
    {
        await using var context = CreateContext();
        var cycle = CreateCycle(Guid.NewGuid());
        cycle.ContractDocuments.Add(new CycleContractDocument
        {
            CycleId = cycle.Id,
            PageNumber = 1,
            FileUrl = "private-uploads/contracts/page-1.pdf"
        });
        context.Cycles.Add(cycle);
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService
        {
            PrivateFilePath = "private-uploads/contracts/page-1.pdf",
            PrivateFile = CreatePrivateFile("page.pdf")
        };
        var noSessionController = CreateController(context, new StubCycleService(), storage: storage);
        var otherUserController = CreateController(context, new StubCycleService(), storage: storage,
            userId: Guid.NewGuid(), role: UserRole.Breeder);

        Assert.IsType<UnauthorizedResult>(await noSessionController.DownloadContractPage(cycle.Id, 1));
        Assert.IsType<ForbidResult>(await otherUserController.DownloadContractPage(cycle.Id, 1));
        Assert.Null(storage.RequestedPrivateFilePath);
    }

    [Fact]
    public async Task DownloadContractPageAsync_ReturnsPrivatePageForOwningBreeder()
    {
        await using var context = CreateContext();
        var breederId = Guid.NewGuid();
        var cycle = CreateCycle(breederId);
        cycle.ContractDocuments.Add(new CycleContractDocument
        {
            CycleId = cycle.Id,
            PageNumber = 2,
            FileUrl = "private-uploads/contracts/page-2.pdf"
        });
        context.Cycles.Add(cycle);
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService
        {
            PrivateFilePath = "private-uploads/contracts/page-2.pdf",
            PrivateFile = CreatePrivateFile("page.pdf")
        };
        var controller = CreateController(context, new StubCycleService(), storage: storage,
            userId: breederId, role: UserRole.Breeder);

        var result = await controller.DownloadContractPage(cycle.Id, 2);

        var file = Assert.IsType<FileStreamResult>(result);
        Assert.Equal($"contract-{cycle.ContractNumber}-page-2.pdf", file.FileDownloadName);
        Assert.Equal("nosniff", controller.Response.Headers["X-Content-Type-Options"]);
        Assert.Equal("private-uploads/contracts/page-2.pdf", storage.RequestedPrivateFilePath);
        await file.FileStream.DisposeAsync();
    }

    [Fact]
    public async Task DownloadSettlementDocumentAsync_AllowsApprovedInvestorAndSetsPrivateResponseHeaders()
    {
        await using var context = CreateContext();
        var investor = CreateBreeder(UserRole.Investor);
        var cycle = CreateCycle(Guid.NewGuid());
        var settlement = new CycleSettlement
        {
            CycleId = cycle.Id,
            Cycle = cycle,
            SettledBy = Guid.NewGuid(),
            SaleReceiptFileUrl = "private-uploads/sales/sale.pdf",
            FeedInvoiceFileUrl = "private-uploads/feed/feed.pdf"
        };
        context.Users.Add(investor);
        context.Cycles.Add(cycle);
        context.CycleSettlements.Add(settlement);
        context.Investments.Add(new Investment
        {
            InvestorId = investor.Id,
            CycleId = cycle.Id,
            Amount = 1_000m,
            Status = InvestmentStatus.Approved
        });
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService
        {
            PrivateFilePath = settlement.FeedInvoiceFileUrl,
            PrivateFile = CreatePrivateFile("feed.pdf")
        };
        var controller = CreateController(context, new StubCycleService(), storage: storage,
            userId: investor.Id, role: UserRole.Investor);

        var result = await controller.DownloadSettlementDocument(cycle.Id, "feed");

        var file = Assert.IsType<FileStreamResult>(result);
        Assert.Equal($"feed-invoice-{cycle.ContractNumber}.pdf", file.FileDownloadName);
        Assert.Equal("nosniff", controller.Response.Headers["X-Content-Type-Options"]);
        Assert.Equal("private, no-store", controller.Response.Headers.CacheControl);
        Assert.Equal(settlement.FeedInvoiceFileUrl, storage.RequestedPrivateFilePath);
        await file.FileStream.DisposeAsync();
    }

    [Fact]
    public async Task DownloadSettlementDocumentAsync_ForbidsInvestorWithoutApprovedInvestment()
    {
        await using var context = CreateContext();
        var investor = CreateBreeder(UserRole.Investor);
        var cycle = CreateCycle(Guid.NewGuid());
        context.Users.Add(investor);
        context.Cycles.Add(cycle);
        context.CycleSettlements.Add(new CycleSettlement
        {
            CycleId = cycle.Id,
            Cycle = cycle,
            SettledBy = Guid.NewGuid(),
            SaleReceiptFileUrl = "private-uploads/sales/sale.pdf"
        });
        context.Investments.Add(new Investment
        {
            InvestorId = investor.Id,
            CycleId = cycle.Id,
            Amount = 1_000m,
            Status = InvestmentStatus.PendingApproval
        });
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService();
        var controller = CreateController(context, new StubCycleService(), storage: storage,
            userId: investor.Id, role: UserRole.Investor);

        var result = await controller.DownloadSettlementDocument(cycle.Id, "sale");

        Assert.IsType<ForbidResult>(result);
        Assert.Null(storage.RequestedPrivateFilePath);
    }

    [Fact]
    public async Task RiskAnalysisAsync_ReturnsPartialForVisibleCycleAndHidesPendingCycleFromInvestor()
    {
        await using var context = CreateContext();
        var report = new AiRiskReportDto { AnalysisReport = "Risk is moderate." };
        var aiRisk = new StubAiRiskService(report);
        var pendingCycle = CreateCycleDto(Guid.NewGuid(), "Cattle", "Pending", "Farm A");
        pendingCycle.Status = CycleStatus.Pending;
        var pendingController = CreateController(context, new StubCycleService(pendingCycle), aiRisk: aiRisk,
            userId: Guid.NewGuid(), role: UserRole.Investor);

        var hiddenResult = await pendingController.RiskAnalysis(pendingCycle.Id);
        Assert.IsType<NotFoundResult>(hiddenResult);
        Assert.Equal(0, aiRisk.AnalysisRequests);

        var fundingCycle = CreateCycleDto(Guid.NewGuid(), "Cattle", "Funding", "Farm A");
        fundingCycle.Status = CycleStatus.Funding;
        var visibleController = CreateController(context, new StubCycleService(fundingCycle), aiRisk: aiRisk,
            userId: Guid.NewGuid(), role: UserRole.Investor);

        var visibleResult = await visibleController.RiskAnalysis(fundingCycle.Id);

        var partial = Assert.IsType<PartialViewResult>(visibleResult);
        Assert.Equal("_RiskAnalysisPartial", partial.ViewName);
        Assert.Same(report, partial.Model);
        Assert.Equal(1, aiRisk.AnalysisRequests);
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static CyclesController CreateController(
        ApplicationDbContext context,
        StubCycleService cycleService,
        StubFileStorageService? storage = null,
        StubMonitoringService? monitoring = null,
        StubAiRiskService? aiRisk = null,
        Guid? userId = null,
        UserRole? role = null)
    {
        var httpContext = new DefaultHttpContext { Session = new TestSession() };
        if (userId.HasValue)
        {
            httpContext.Session.SetString("UserId", userId.Value.ToString());
        }
        if (role.HasValue)
        {
            httpContext.Session.SetString("UserRole", role.Value.ToString());
        }

        var controller = new CyclesController(
            cycleService,
            monitoring ?? new StubMonitoringService(),
            aiRisk ?? new StubAiRiskService(new AiRiskReportDto()),
            context,
            storage ?? new StubFileStorageService())
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };
        return controller;
    }

    private static CycleDto CreateCycleDto(Guid breederId, string animalType, string description, string breederName) => new()
    {
        Id = Guid.NewGuid(),
        BreederId = breederId,
        AnimalType = animalType,
        Description = description,
        BreederName = breederName,
        Status = CycleStatus.Funding,
        FundingGoal = 5_000m,
        StartPricePerHead = 1_000m,
        AvailableHeads = 5
    };

    private static Cycle CreateCycle(Guid breederId) => new()
    {
        Id = Guid.NewGuid(),
        BreederId = breederId,
        AnimalType = "Cattle",
        ContractNumber = $"TEST-{Guid.NewGuid():N}",
        TotalHeads = 1,
        AvailableHeads = 1,
        StartPricePerHead = 1_000m,
        FundingGoal = 1_000m
    };

    private static User CreateBreeder(UserRole role = UserRole.Breeder) => new()
    {
        Id = Guid.NewGuid(),
        Name = "Test user",
        Phone = "01012345678",
        PasswordHash = "hash",
        Role = role,
        Status = UserStatus.Active
    };

    private static StoredPrivateFile CreatePrivateFile(string fileName) =>
        new(new MemoryStream([1, 2, 3]), "application/pdf", fileName);

    private sealed class StubCycleService(params CycleDto[] cycles) : ICycleService
    {
        private readonly CycleDto[] _cycles = cycles;
        public CycleStatus? RequestedStatus { get; private set; }

        public Task<List<AnimalDto>> GetAvailableAnimalsAsync() => Task.FromResult(new List<AnimalDto>());
        public Task<List<CycleDto>> GetAllCyclesAsync(CycleStatus? status = null)
        {
            RequestedStatus = status;
            return Task.FromResult(_cycles.Where(cycle => status == null || cycle.Status == status).ToList());
        }
        public Task<List<CycleDto>> GetBreederCyclesAsync(Guid breederId) => Task.FromResult(new List<CycleDto>());
        public Task<CycleDto?> GetCycleByIdAsync(Guid id) => Task.FromResult(_cycles.SingleOrDefault(cycle => cycle.Id == id));
        public Task<CycleDto> CreateCycleAsync(Guid breederId, CreateCycleDto dto) => throw new NotImplementedException();
        public Task<bool> ApproveCycleAsync(Guid cycleId, Guid adminId) => throw new NotImplementedException();
        public Task<bool> StartProductionAsync(Guid cycleId) => throw new NotImplementedException();
        public Task<bool> RejectCycleAsync(Guid cycleId, Guid adminId, string? reason) => throw new NotImplementedException();
    }

    private sealed class StubMonitoringService : IMonitoringService
    {
        public int TimelineRequests { get; private set; }
        public Task<CycleLogDto> AddDailyLogAsync(Guid cycleId, Dawab.Application.DTOs.CycleLogs.CreateCycleLogDto dto) =>
            throw new NotImplementedException();
        public Task<List<CycleLogDto>> GetCycleTimelineAsync(Guid cycleId)
        {
            TimelineRequests++;
            return Task.FromResult(new List<CycleLogDto>());
        }
    }

    private sealed class StubAiRiskService(AiRiskReportDto report) : IAiRiskService
    {
        public int AnalysisRequests { get; private set; }
        public Task<AiRiskReportDto> AnalyzeCycleRiskAsync(Guid cycleId)
        {
            AnalysisRequests++;
            return Task.FromResult(report);
        }
    }

    private sealed class StubFileStorageService : IFileStorageService
    {
        public string? PrivateFilePath { get; init; }
        public StoredPrivateFile? PrivateFile { get; init; }
        public string? RequestedPrivateFilePath { get; private set; }

        public Task<string> SaveFileAsync(Stream fileStream, string fileName, string folder) =>
            throw new NotImplementedException();
        public Task<string> SavePrivateFileAsync(Stream fileStream, string fileName, string folder) =>
            throw new NotImplementedException();
        public Task<StoredPrivateFile?> GetPrivateFileAsync(string relativePath)
        {
            RequestedPrivateFilePath = relativePath;
            return Task.FromResult(relativePath == PrivateFilePath ? PrivateFile : null);
        }
        public Task<string?> CopyPublicUploadToPrivateAsync(string publicUrl, string folder) =>
            throw new NotImplementedException();
        public Task<bool> DeletePublicUploadAsync(string publicUrl) => throw new NotImplementedException();
        public Task<bool> DeleteFileAsync(string relativePath) => throw new NotImplementedException();
    }

    private sealed class TestSession : ISession
    {
        private readonly Dictionary<string, byte[]> _values = new(StringComparer.Ordinal);
        public string Id { get; } = Guid.NewGuid().ToString("N");
        public bool IsAvailable => true;
        public IEnumerable<string> Keys => _values.Keys;
        public void Clear() => _values.Clear();
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Remove(string key) => _values.Remove(key);
        public void Set(string key, byte[] value) => _values[key] = value;
        public bool TryGetValue(string key, [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out byte[] value) =>
            _values.TryGetValue(key, out value);
    }
}
