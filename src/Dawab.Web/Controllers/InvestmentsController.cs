using Dawab.Application.Common.Interfaces;
using Dawab.Application.DTOs.Investments;
using Dawab.Domain.Enums;
using Dawab.Web.Filters;
using Dawab.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Dawab.Web.Controllers;

[RequireRole(UserRole.Investor)]
public class InvestmentsController : Controller
{
    private readonly IInvestmentService _investmentService;
    private readonly ICycleService _cycleService;
    private readonly IFileStorageService _fileStorageService;
    private readonly IApplicationDbContext _context;

    public InvestmentsController(
        IInvestmentService investmentService,
        ICycleService cycleService,
        IFileStorageService fileStorageService,
        IApplicationDbContext context)
    {
        _investmentService = investmentService;
        _cycleService = cycleService;
        _fileStorageService = fileStorageService;
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> Dashboard()
    {
        if (!Guid.TryParse(HttpContext.Session.GetString("UserId"), out var userId))
        {
            return RedirectToAction("Login", "Auth");
        }

        var user = await _context.Users.AsNoTracking().SingleOrDefaultAsync(account => account.Id == userId);
        if (user == null)
        {
            HttpContext.Session.Clear();
            TempData["ErrorMessage"] = "تعذر العثور على الحساب الحالي. يرجى تسجيل الدخول مرة أخرى.";
            return RedirectToAction("Login", "Auth");
        }

        var availableCycles = await _cycleService.GetAllCyclesAsync(CycleStatus.Funding);
        await SetAvailableInvestmentAmountsAsync(availableCycles);

        var model = new InvestorDashboardViewModel
        {
            AccountStatus = user.Status,
            AvailableCycles = availableCycles.Where(cycle => cycle.AvailableInvestmentAmount > 0).ToList(),
            Investments = await _investmentService.GetInvestorPortfolioAsync(userId)
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Portfolio()
    {
        if (!Guid.TryParse(HttpContext.Session.GetString("UserId"), out var userId))
        {
            return RedirectToAction("Login", "Auth");
        }

        var investments = await _investmentService.GetInvestorPortfolioAsync(userId);
        return View(investments);
    }

    // HTMX: Load Investment Modal
    [HttpGet]
    public async Task<IActionResult> InvestModal(Guid cycleId)
    {
        if (!Guid.TryParse(HttpContext.Session.GetString("UserId"), out var userId))
        {
            return Unauthorized();
        }

        var investor = await _context.Users.AsNoTracking()
            .SingleOrDefaultAsync(user => user.Id == userId && user.Role == UserRole.Investor);
        if (investor?.Status != UserStatus.Active)
        {
            return PartialView("_InvestmentBlockedPartial");
        }

        var cycle = await _cycleService.GetCycleByIdAsync(cycleId);
        if (cycle == null)
        {
            return NotFound();
        }
        if (cycle.Status != CycleStatus.Funding)
        {
            return PartialView("_InvestmentUnavailablePartial");
        }
        if (cycle.RemainingFunding <= 0 || cycle.StartPricePerHead <= 0 || cycle.AvailableHeads <= 0)
        {
            return PartialView("_InvestmentUnavailablePartial");
        }

        var pendingInvestments = _context.Investments
            .Where(investment => investment.CycleId == cycleId && investment.Status == InvestmentStatus.PendingApproval);
        var pendingAmount = await pendingInvestments.SumAsync(investment => (decimal?)investment.Amount) ?? 0m;
        var pendingHeads = await pendingInvestments.SumAsync(investment => (int?)investment.HeadsCount) ?? 0;
        var remainingAmount = Math.Max(0m, cycle.RemainingFunding - pendingAmount);
        var remainingHeads = Math.Max(0, cycle.AvailableHeads - pendingHeads);
        var availableAmount = Math.Min(remainingAmount, remainingHeads * cycle.StartPricePerHead);
        var maximumAmount = Math.Floor(availableAmount / cycle.StartPricePerHead) * cycle.StartPricePerHead;
        if (maximumAmount < cycle.StartPricePerHead)
        {
            return PartialView("_InvestmentUnavailablePartial");
        }

        var feeCalc = await _investmentService.CalculateFeesAsync(cycle.StartPricePerHead, true);

        var model = new InvestModalViewModel
        {
            Cycle = cycle,
            Amount = cycle.StartPricePerHead,
            MaximumAmount = maximumAmount,
            AvailableAmount = maximumAmount,
            HasAnimalInsurance = true,
            PlatformFee = feeCalc.PlatformFee,
            AnimalInsuranceFee = feeCalc.AnimalInsuranceFee,
            TotalAmountToPay = feeCalc.TotalAmountToPay
        };

        return PartialView("_InvestModalPartial", model);
    }

    // HTMX: Dynamic Live Fee Calculation
    [HttpGet]
    public async Task<IActionResult> CalculateFee(decimal amount, bool hasInsurance)
    {
        var fee = await _investmentService.CalculateFeesAsync(amount, hasInsurance);
        return PartialView("_FeeBreakdownPartial", fee);
    }

    // POST: Submit Investment with bank transfer receipt
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(CreateInvestmentDto dto, IFormFile? receiptFile)
    {
        var userId = Guid.Parse(HttpContext.Session.GetString("UserId")!);
        var investor = await _context.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Id == userId);
        if (investor == null)
        {
            HttpContext.Session.Clear();
            TempData["ErrorMessage"] = "تعذر العثور على الحساب الحالي. يرجى تسجيل الدخول مرة أخرى.";
            return RedirectToAction("Login", "Auth");
        }

        if (investor.Status != UserStatus.Active)
        {
            TempData["ErrorMessage"] = "يجب تفعيل حسابك من الإدارة قبل إرسال طلب استثمار.";
            return RedirectToAction("Dashboard");
        }

        if (receiptFile == null || receiptFile.Length == 0)
        {
            TempData["ErrorMessage"] = "يرجى إرفاق إيصال التحويل قبل إرسال طلب الاستثمار.";
            return RedirectToAction("Dashboard");
        }

        if (receiptFile.Length > 0)
        {
            using var stream = receiptFile.OpenReadStream();
            dto.TransferReceiptUrl = await _fileStorageService.SaveFileAsync(stream, receiptFile.FileName, "receipts");
        }

        try
        {
            await _investmentService.CreateInvestmentAsync(userId, dto);
            TempData["SuccessMessage"] = "تم إرسال طلب الاستثمار بنجاح! سيتم مراجعة إيصال التحويل واعتماده من قبل الإدارة فوراً.";
        }
        catch (InvalidOperationException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            if (ex.Message.StartsWith("المبلغ المطلوب أكبر من المتاح", StringComparison.Ordinal)
                || ex.Message.StartsWith("لم تعد هناك وحدات متاحة", StringComparison.Ordinal))
            {
                return RedirectToAction(nameof(Dashboard));
            }
        }

        return RedirectToAction("Portfolio");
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
                && investment.Status == InvestmentStatus.PendingApproval)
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
}
