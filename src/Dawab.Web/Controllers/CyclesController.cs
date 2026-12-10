using Dawab.Application.Common.Interfaces;
using Dawab.Domain.Enums;
using Dawab.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Dawab.Web.Controllers;

public class CyclesController : Controller
{
    private readonly ICycleService _cycleService;
    private readonly IMonitoringService _monitoringService;
    private readonly IAiRiskService _aiRiskService;
    private readonly IApplicationDbContext _context;
    private readonly IFileStorageService _fileStorageService;

    public CyclesController(
        ICycleService cycleService,
        IMonitoringService monitoringService,
        IAiRiskService aiRiskService,
        IApplicationDbContext context,
        IFileStorageService fileStorageService)
    {
        _cycleService = cycleService;
        _monitoringService = monitoringService;
        _aiRiskService = aiRiskService;
        _context = context;
        _fileStorageService = fileStorageService;
    }

    public async Task<IActionResult> Index(string? search)
    {
        var cycles = await _cycleService.GetAllCyclesAsync(CycleStatus.Funding);
        await SetAvailableInvestmentAmountsAsync(cycles);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            cycles = cycles.Where(c => c.AnimalType.ToLower().Contains(s) || c.Description.ToLower().Contains(s) || c.BreederName.ToLower().Contains(s)).ToList();
        }

        var viewModel = new CyclesListViewModel
        {
            Cycles = cycles,
            SearchTerm = search
        };

        return View(viewModel);
    }

    public async Task<IActionResult> Details(Guid id)
    {
        var cycle = await _cycleService.GetCycleByIdAsync(id);
        if (cycle == null || !CanViewCycle(cycle))
        {
            return NotFound();
        }

        var logs = await _monitoringService.GetCycleTimelineAsync(id);
        if (cycle.Status == CycleStatus.Funding)
        {
            await SetAvailableInvestmentAmountsAsync(new List<Dawab.Application.DTOs.Cycles.CycleDto> { cycle });
        }

        var canDownloadSaleReceipt = false;
        if (cycle.SaleReceiptAvailable && Guid.TryParse(HttpContext.Session.GetString("UserId"), out var userId))
        {
            var role = HttpContext.Session.GetString("UserRole");
            canDownloadSaleReceipt = role == UserRole.Admin.ToString()
                || (role == UserRole.Breeder.ToString() && cycle.BreederId == userId)
                || (role == UserRole.Investor.ToString()
                    && await _context.Investments.AnyAsync(investment => investment.CycleId == id
                        && investment.InvestorId == userId
                        && investment.Status == Dawab.Domain.Enums.InvestmentStatus.Approved));
        }

        var isAdmin = HttpContext.Session.GetString("UserRole") == UserRole.Admin.ToString();
        var breederReview = isAdmin && cycle.Status == CycleStatus.Pending
            ? await _context.Users
                .Where(user => user.Id == cycle.BreederId)
                .Select(user => new
                {
                    user.Phone,
                    KycVerified = user.KycDocument != null && user.KycDocument.IsVerified,
                    FarmName = user.BreederProfile != null ? user.BreederProfile.FarmName : null,
                    PhysicalPapersVerified = user.BreederProfile != null && user.BreederProfile.PhysicalPapersVerified,
                    AvailableSpace = user.BreederProfile != null ? user.BreederProfile.AvailableSpace : 0,
                    SpaceLimit = user.BreederProfile != null ? user.BreederProfile.SpaceLimit : 0
                })
                .SingleOrDefaultAsync()
            : null;

        var viewModel = new CycleDetailsViewModel
        {
            Cycle = cycle,
            Logs = logs,
            CanDownloadSaleReceipt = canDownloadSaleReceipt,
            IsAdmin = isAdmin,
            BreederKycVerified = breederReview?.KycVerified ?? false,
            BreederPhysicalPapersVerified = breederReview?.PhysicalPapersVerified ?? false,
            BreederFarmName = breederReview?.FarmName,
            BreederPhone = breederReview?.Phone,
            BreederAvailableSpace = breederReview?.AvailableSpace ?? 0,
            BreederSpaceLimit = breederReview?.SpaceLimit ?? 0
        };

        return View(viewModel);
    }

    [HttpGet]
    public async Task<IActionResult> DownloadContractPage(Guid cycleId, int page)
    {
        if (!Guid.TryParse(HttpContext.Session.GetString("UserId"), out var userId))
        {
            return Unauthorized();
        }

        var cycle = await _context.Cycles
            .Include(item => item.ContractDocuments)
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == cycleId);
        if (cycle == null)
        {
            return NotFound();
        }

        var role = HttpContext.Session.GetString("UserRole");
        var isAdmin = role == UserRole.Admin.ToString();
        var isCycleBreeder = role == UserRole.Breeder.ToString() && cycle.BreederId == userId;
        if (!isAdmin && !isCycleBreeder)
        {
            return Forbid();
        }

        var document = cycle.ContractDocuments.SingleOrDefault(item => item.PageNumber == page);
        if (document == null)
        {
            return NotFound();
        }

        var file = await _fileStorageService.GetPrivateFileAsync(document.FileUrl);
        if (file == null)
        {
            return NotFound();
        }

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        var extension = Path.GetExtension(file.FileName);
        return File(file.Content, file.ContentType, $"contract-{cycle.ContractNumber}-page-{page}{extension}");
    }

    [HttpGet]
    public async Task<IActionResult> DownloadSettlementDocument(Guid cycleId, string documentType)
    {
        if (!Guid.TryParse(HttpContext.Session.GetString("UserId"), out var userId))
        {
            return Unauthorized();
        }

        var settlement = await _context.CycleSettlements
            .Include(item => item.Cycle)
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.CycleId == cycleId);
        if (settlement == null)
        {
            return NotFound();
        }

        var role = HttpContext.Session.GetString("UserRole");
        var isAdmin = role == UserRole.Admin.ToString();
        var isCycleBreeder = role == UserRole.Breeder.ToString() && settlement.Cycle.BreederId == userId;
        var isCycleInvestor = role == UserRole.Investor.ToString()
            && await _context.Investments.AnyAsync(investment => investment.CycleId == cycleId
                && investment.InvestorId == userId
                && investment.Status == Dawab.Domain.Enums.InvestmentStatus.Approved);
        if (!isAdmin && !isCycleBreeder && !isCycleInvestor)
        {
            return Forbid();
        }

        var relativePath = documentType switch
        {
            "sale" => settlement.SaleReceiptFileUrl,
            "feed" => settlement.FeedInvoiceFileUrl,
            _ => null
        };
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return NotFound();
        }

        var file = await _fileStorageService.GetPrivateFileAsync(relativePath);
        if (file == null)
        {
            return NotFound();
        }

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers.CacheControl = "private, no-store";
        var extension = Path.GetExtension(file.FileName);
        var fileName = documentType == "feed" ? "feed-invoice" : "sale-invoice";
        return File(file.Content, file.ContentType, $"{fileName}-{settlement.Cycle.ContractNumber}{extension}");
    }

    // HTMX Endpoint: Returns AI Risk Analysis
    [HttpGet]
    public async Task<IActionResult> RiskAnalysis(Guid id)
    {
        var cycle = await _cycleService.GetCycleByIdAsync(id);
        if (cycle == null || !CanViewCycle(cycle))
        {
            return NotFound();
        }

        var report = await _aiRiskService.AnalyzeCycleRiskAsync(id);
        return PartialView("_RiskAnalysisPartial", report);
    }

    private async Task SetAvailableInvestmentAmountsAsync(List<Dawab.Application.DTOs.Cycles.CycleDto> cycles)
    {
        var cycleIds = cycles.Select(cycle => cycle.Id).ToList();
        if (cycleIds.Count == 0)
        {
            return;
        }

        var pendingByCycle = await _context.Investments
            .Where(investment => cycleIds.Contains(investment.CycleId)
                && investment.Status == Dawab.Domain.Enums.InvestmentStatus.PendingApproval)
            .GroupBy(investment => investment.CycleId)
            .Select(group => new
            {
                CycleId = group.Key,
                Amount = group.Sum(investment => investment.Amount),
                Heads = group.Sum(investment => investment.HeadsCount)
            })
            .ToDictionaryAsync(group => group.CycleId);

        foreach (var cycle in cycles)
        {
            pendingByCycle.TryGetValue(cycle.Id, out var pending);
            var availableFunding = Math.Max(0m, cycle.RemainingFunding - (pending?.Amount ?? 0m));
            var availableHeads = Math.Max(0, cycle.AvailableHeads - (pending?.Heads ?? 0));
            var availableAmount = Math.Min(availableFunding, availableHeads * cycle.StartPricePerHead);
            cycle.AvailableInvestmentAmount = cycle.StartPricePerHead > 0
                ? Math.Floor(availableAmount / cycle.StartPricePerHead) * cycle.StartPricePerHead
                : 0m;
        }
    }

    private bool CanViewCycle(Dawab.Application.DTOs.Cycles.CycleDto cycle)
    {
        if (cycle.Status is not (CycleStatus.Pending or CycleStatus.Rejected or CycleStatus.Cancelled))
        {
            return true;
        }

        var currentRole = HttpContext.Session.GetString("UserRole");
        var isBreederOwner = currentRole == UserRole.Breeder.ToString()
            && Guid.TryParse(HttpContext.Session.GetString("UserId"), out var currentUserId)
            && cycle.BreederId == currentUserId;

        return currentRole == UserRole.Admin.ToString() || isBreederOwner;
    }
}
