using Dawab.Application.Common.Interfaces;
using Dawab.Application.DTOs.Dashboard;
using Dawab.Application.DTOs.Settlements;
using Dawab.Web.Filters;
using Dawab.Web.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Dawab.Web.Controllers;

[RequireRole(Dawab.Domain.Enums.UserRole.Admin)]
public class AdminController : Controller
{
    private readonly IAdminService _adminService;
    private readonly ICycleService _cycleService;
    private readonly IInvestmentService _investmentService;
    private readonly IFileStorageService _fileStorage;

    public AdminController(IAdminService adminService, ICycleService cycleService, IInvestmentService investmentService, IFileStorageService fileStorage)
    {
        _adminService = adminService;
        _cycleService = cycleService;
        _investmentService = investmentService;
        _fileStorage = fileStorage;
    }

    [HttpGet]
    public async Task<IActionResult> Dashboard(Guid? investorId)
    {
        var model = await _adminService.GetDashboardDataAsync();
        SetPendingNotificationCounts(model);
        if (investorId.HasValue)
        {
            var investor = await _adminService.GetUserReviewAsync(investorId.Value);
            if (investor == null || investor.Role != Dawab.Domain.Enums.UserRole.Investor)
            {
                return NotFound();
            }

            model.InvestorPayouts = model.InvestorPayouts
                .Where(payout => payout.InvestorId == investorId.Value)
                .ToList();
            ViewData["AdminPayoutInvestorName"] = investor.Name;
            ViewData["AdminPayoutInvestorId"] = investor.Id;
        }

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> ReviewUser(Guid id)
    {
        var model = await _adminService.GetUserReviewAsync(id);
        if (model == null)
        {
            return NotFound();
        }

        SetPendingNotificationCounts(await _adminService.GetDashboardDataAsync());
        ViewData["KycApprovalIssues"] = await _adminService.GetUserKycApprovalIssuesAsync(id);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> InvestorDetails(Guid id)
    {
        var investor = await _adminService.GetUserReviewAsync(id);
        if (investor == null || investor.Role != Dawab.Domain.Enums.UserRole.Investor)
        {
            return NotFound();
        }

        SetPendingNotificationCounts(await _adminService.GetDashboardDataAsync());
        return View(new AdminInvestorDetailsViewModel
        {
            Investor = investor,
            Investments = await _investmentService.GetInvestorPortfolioAsync(id)
        });
    }

    [HttpGet]
    public async Task<IActionResult> ReviewUserDocument(Guid id, string documentType)
    {
        var user = await _adminService.GetUserReviewAsync(id);
        if (user == null)
        {
            return NotFound();
        }

        var path = documentType switch
        {
            "IbanProof" => user.IbanDocumentUrl,
            "IdCardFront" => user.IdCardFrontUrl,
            "IdCardBack" => user.IdCardBackUrl,
            "CriminalRecord" => user.CriminalRecordUrl,
            "FarmDocuments" => user.FarmDocumentsUrl,
            "AgriculturalCard" => user.AgriculturalCardUrl,
            "Contract" => user.ContractUrl,
            _ => null
        };
        if (string.IsNullOrWhiteSpace(path))
        {
            return NotFound();
        }

        var file = await _fileStorage.GetPrivateFileAsync(path);
        if (file == null)
        {
            return NotFound();
        }

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(file.Content, file.ContentType);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewUserKyc(Guid id, bool approve, string? reason)
    {
        if (!approve && string.IsNullOrWhiteSpace(reason))
        {
            TempData["ErrorMessage"] = "اكتب سبب رفض التوثيق ليتمكن المستخدم من تصحيح بياناته.";
            return RedirectToAction(nameof(ReviewUser), new { id });
        }

        if (approve)
        {
            var approvalIssues = await _adminService.GetUserKycApprovalIssuesAsync(id);
            if (approvalIssues.Count > 0)
            {
                TempData["ErrorMessage"] = "لا يمكن اعتماد التوثيق بعد. النواقص: " + string.Join(" ", approvalIssues);
                return RedirectToAction(nameof(ReviewUser), new { id });
            }
        }

        var updated = approve
            ? await _adminService.ApproveUserAsync(id)
            : await _adminService.RejectUserAsync(id, reason!.Trim());
        TempData[updated ? "SuccessMessage" : "ErrorMessage"] = updated
            ? approve ? "تم اعتماد التوثيق وتفعيل الحساب." : "تم رفض التوثيق وحفظ سبب الرفض."
            : "تعذر إتمام المراجعة؛ ربما تغيرت بيانات المستخدم أثناء المراجعة. حدّث الصفحة وحاول مرة أخرى.";
        return RedirectToAction(nameof(ReviewUser), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyUserPhysicalPapers(Guid breederId)
    {
        var verified = await _adminService.VerifyPhysicalPapersAsync(breederId);
        TempData[verified ? "SuccessMessage" : "ErrorMessage"] = verified
            ? "تم اعتماد الأوراق الورقية للمربي."
            : "تعذر اعتماد الأوراق؛ تأكد من وجود ملف المربي.";
        return RedirectToAction(nameof(ReviewUser), new { id = breederId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddAnimal(AnimalViewModel model)
    {
        if (!ModelState.IsValid || model.DefaultTargetWeight <= model.DefaultInitialWeight)
        {
            TempData["ErrorMessage"] = ModelState.IsValid
                ? "الوزن المستهدف الافتراضي يجب أن يكون أكبر من الوزن الابتدائي."
                : string.Join(" ", ModelState.Values.SelectMany(value => value.Errors).Select(error => error.ErrorMessage));
            return RedirectToAction("Dashboard", new { tab = "animals" });
        }

        var added = await _adminService.AddAnimalAsync(new Dawab.Application.DTOs.Cycles.AnimalDto
        {
            Name = model.Name,
            DefaultInitialWeight = model.DefaultInitialWeight,
            DefaultTargetWeight = model.DefaultTargetWeight,
            DefaultPricePerHead = model.DefaultPricePerHead,
            DefaultBarnInsuranceRate = model.DefaultBarnInsuranceRate,
            DefaultDurationDays = model.DefaultDurationDays
        });
        TempData[added ? "SuccessMessage" : "ErrorMessage"] = added
            ? "تمت إضافة نوع الحيوان إلى قائمة الدورات."
            : "تعذرت الإضافة؛ قد يكون الاسم مستخدماً أو أن بيانات الأوزان غير صحيحة.";
        return RedirectToAction("Dashboard", new { tab = "animals" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateAnimal(Guid id, AnimalViewModel model)
    {
        if (!ModelState.IsValid || model.DefaultTargetWeight <= model.DefaultInitialWeight)
        {
            TempData["ErrorMessage"] = ModelState.IsValid
                ? "الوزن المستهدف الافتراضي يجب أن يكون أكبر من الوزن الابتدائي."
                : string.Join(" ", ModelState.Values.SelectMany(value => value.Errors).Select(error => error.ErrorMessage));
            return RedirectToAction("Dashboard", new { tab = "animals" });
        }

        var updated = await _adminService.UpdateAnimalAsync(new Dawab.Application.DTOs.Cycles.AnimalDto
        {
            Id = id,
            Name = model.Name,
            DefaultInitialWeight = model.DefaultInitialWeight,
            DefaultTargetWeight = model.DefaultTargetWeight,
            DefaultPricePerHead = model.DefaultPricePerHead,
            DefaultBarnInsuranceRate = model.DefaultBarnInsuranceRate,
            DefaultDurationDays = model.DefaultDurationDays
        });
        TempData[updated ? "SuccessMessage" : "ErrorMessage"] = updated
            ? "تم تحديث نوع الحيوان والقيم الافتراضية."
            : "تعذر التحديث؛ تحقق من الاسم والقيم أو تأكد أن النوع ما زال موجوداً.";
        return RedirectToAction("Dashboard", new { tab = "animals" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetAnimalActive(Guid id, bool isActive)
    {
        var updated = await _adminService.SetAnimalActiveAsync(id, isActive);
        TempData[updated ? "SuccessMessage" : "ErrorMessage"] = updated
            ? isActive ? "تم تفعيل نوع الحيوان." : "تم إيقاف نوع الحيوان عن الظهور للمربين."
            : "تعذر تحديث نوع الحيوان.";
        return RedirectToAction("Dashboard", new { tab = "animals" });
    }

    [HttpPost]
    public async Task<IActionResult> ApproveUser(Guid id, string tab = "overview")
    {
        await _adminService.ApproveUserAsync(id);
        TempData["SuccessMessage"] = "تم تفعيل حساب المستخدم بنجاح.";
        return RedirectToDashboardTab(tab);
    }

    [HttpPost]
    public async Task<IActionResult> RejectUser(Guid id, string? reason, string tab = "overview")
    {
        await _adminService.RejectUserAsync(id, reason);
        TempData["SuccessMessage"] = "تم رفض حساب المستخدم.";
        return RedirectToDashboardTab(tab);
    }

    [HttpPost]
    public async Task<IActionResult> VerifyPhysicalPapers(Guid breederId, string tab = "overview")
    {
        await _adminService.VerifyPhysicalPapersAsync(breederId);
        TempData["SuccessMessage"] = "تم تأكيد وصول الأوراق المادية والفيش الجنائي وتوثيق المربي بنجاح.";
        return RedirectToDashboardTab(tab);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateBreederCapacity(Guid breederId, int spaceLimit, string tab = "users")
    {
        var updated = await _adminService.UpdateBreederCapacityAsync(breederId, spaceLimit);
        TempData[updated ? "SuccessMessage" : "ErrorMessage"] = updated
            ? "تم تحديث الطاقة الاستيعابية للمربي."
            : "تعذر تحديث السعة؛ لا يمكن أن تقل عن عدد الرؤوس المشغولة حالياً.";
        return RedirectToDashboardTab(tab);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveCycle(Guid id, string tab = "overview", string? returnUrl = null)
    {
        var adminId = GetCurrentAdminId();
        var approved = await _adminService.ApproveCycleAsync(id, adminId);
        TempData[approved ? "SuccessMessage" : "ErrorMessage"] = approved
            ? "تم اعتماد الدورة وفتحها للتمويل."
            : "تعذر اعتماد الدورة؛ تحقق من حالتها وتأكد من وجود رقم العقد وصور جميع صفحاته.";
        return RedirectAfterCycleReview(returnUrl, tab);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectCycle(Guid id, string? reason, string tab = "overview", string? returnUrl = null)
    {
        reason = reason?.Trim();
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 500)
        {
            TempData["ErrorMessage"] = "اكتب سبب الرفض، على ألا يتجاوز 500 حرف.";
            return RedirectAfterCycleReview(returnUrl, tab);
        }

        var rejected = await _adminService.RejectCycleAsync(id, GetCurrentAdminId(), reason);
        TempData[rejected ? "SuccessMessage" : "ErrorMessage"] = rejected
            ? "تم رفض الدورة وإبلاغ المربي بالحالة من خلال لوحة التحكم."
            : "تعذر رفض الدورة؛ قد لا تكون في انتظار المراجعة.";
        return RedirectAfterCycleReview(returnUrl, tab);
    }

    [HttpPost]
    public async Task<IActionResult> StartProduction(Guid id, string tab = "overview")
    {
        var started = await _adminService.StartProductionAsync(id);
        TempData[started ? "SuccessMessage" : "ErrorMessage"] = started
            ? "اكتمل التمويل وتم بدء مرحلة الإنتاج."
            : "لا يمكن بدء الإنتاج قبل اكتمال التمويل ومراجعة جميع طلبات الاستثمار.";
        return RedirectToDashboardTab(tab);
    }

    [HttpPost]
    public async Task<IActionResult> ApproveInvestment(Guid id, string tab = "overview")
    {
        var adminId = GetCurrentAdminId();
        var approved = await _adminService.ApproveInvestmentAsync(id, adminId);
        TempData[approved ? "SuccessMessage" : "ErrorMessage"] = approved
            ? "تم تأكيد التحويل البنكي وتحديث تمويل الدورة وتوليد كود العقد الموحد."
            : "تعذر اعتماد الطلب؛ قد تكون الدورة أغلقت للتمويل أو تجاوز المبلغ المتبقي.";
        return RedirectToDashboardTab(tab);
    }

    [HttpPost]
    public async Task<IActionResult> RejectInvestment(Guid id, string? reason, string tab = "overview")
    {
        var adminId = GetCurrentAdminId();
        var rejected = await _adminService.RejectInvestmentAsync(id, adminId, reason);
        TempData[rejected ? "SuccessMessage" : "ErrorMessage"] = rejected
            ? "تم رفض طلب الاستثمار."
            : "تعذر رفض الطلب؛ تحقق من حالته الحالية.";
        return RedirectToDashboardTab(tab);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkPayoutTransferred(Guid id, string transferReference, string tab = "overview")
    {
        var marked = await _adminService.MarkPayoutTransferredAsync(id, transferReference);
        TempData[marked ? "SuccessMessage" : "ErrorMessage"] = marked
            ? "تم تسجيل تحويل مستحق المستثمر."
            : "تعذر تسجيل التحويل؛ راجع رقم التحويل وتأكد أن المستحق لم يُسجل محولاً مسبقاً.";
        return RedirectToDashboardTab(tab);
    }

    // HTMX: Settle Cycle Modal
    [HttpGet]
    public async Task<IActionResult> SettleModal(Guid cycleId)
    {
        var cycle = await _cycleService.GetCycleByIdAsync(cycleId);
        if (cycle == null) return NotFound();

        var model = new SettleCycleViewModel
        {
            CycleId = cycle.Id,
            AnimalType = cycle.AnimalType,
            FundingGoal = cycle.CurrentFunding,
            FinalSalePrice = 0m
        };

        return PartialView("_SettleModalPartial", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SettleCycle(SettleCycleViewModel model, IFormFile? saleReceipt, IFormFile? feedInvoice, string tab = "overview")
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = string.Join(" ", ModelState.Values.SelectMany(value => value.Errors).Select(error => error.ErrorMessage));
            return RedirectToDashboardTab(tab);
        }

        if (saleReceipt == null || saleReceipt.Length == 0)
        {
            TempData["ErrorMessage"] = "ارفع فاتورة البيع قبل إغلاق الدورة.";
            return RedirectToDashboardTab(tab);
        }

        if (saleReceipt.Length > 5 * 1024 * 1024 || !await IsSupportedSaleReceiptAsync(saleReceipt))
        {
            TempData["ErrorMessage"] = "فاتورة البيع يجب أن تكون صورة JPG أو PNG أو WebP أو ملف PDF صالحاً، وبحجم لا يتجاوز 5 ميجابايت.";
            return RedirectToDashboardTab(tab);
        }

        if (feedInvoice == null || feedInvoice.Length == 0)
        {
            TempData["ErrorMessage"] = "ارفع صورة فاتورة الأعلاف قبل إغلاق الدورة.";
            return RedirectToDashboardTab(tab);
        }

        if (feedInvoice.Length > 5 * 1024 * 1024 || !await IsSupportedSaleReceiptAsync(feedInvoice))
        {
            TempData["ErrorMessage"] = "فاتورة الأعلاف يجب أن تكون صورة JPG أو PNG أو WebP أو ملف PDF صالحاً، وبحجم لا يتجاوز 5 ميجابايت.";
            return RedirectToDashboardTab(tab);
        }

        string? receiptPath = null;
        string? feedInvoicePath = null;
        try
        {
            await using (var stream = saleReceipt.OpenReadStream())
            {
                receiptPath = await _fileStorage.SavePrivateFileAsync(stream, saleReceipt.FileName, "sale-receipts");
            }
            await using (var stream = feedInvoice.OpenReadStream())
            {
                feedInvoicePath = await _fileStorage.SavePrivateFileAsync(stream, feedInvoice.FileName, "feed-invoices");
            }

            await _adminService.SettleCycleAsync(GetCurrentAdminId(), new SettleCycleDto
            {
                CycleId = model.CycleId,
                FinalSalePrice = model.FinalSalePrice,
                Notes = model.Notes,
                SaleReceiptFileUrl = receiptPath,
                FeedInvoiceFileUrl = feedInvoicePath
            });
            TempData["SuccessMessage"] = "تم إنهاء الدورة وحفظ فاتورة البيع وصورة فاتورة الأعلاف وإنشاء مستحقات المستثمرين.";
        }
        catch (InvalidOperationException exception)
        {
            if (receiptPath != null)
            {
                await _fileStorage.DeleteFileAsync(receiptPath);
            }
            if (feedInvoicePath != null)
            {
                await _fileStorage.DeleteFileAsync(feedInvoicePath);
            }
            TempData["ErrorMessage"] = exception.Message;
        }

        return RedirectToDashboardTab(tab);
    }

    private static async Task<bool> IsSupportedSaleReceiptAsync(IFormFile file)
    {
        var extension = Path.GetExtension(file.FileName);
        await using var stream = file.OpenReadStream();
        var header = new byte[12];
        var bytesRead = await stream.ReadAsync(header);
        var isJpeg = (extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
                || extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
            && bytesRead >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
        var isPng = extension.Equals(".png", StringComparison.OrdinalIgnoreCase)
            && bytesRead >= 8
            && header.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        var isWebp = extension.Equals(".webp", StringComparison.OrdinalIgnoreCase)
            && bytesRead >= 12
            && header.AsSpan(0, 4).SequenceEqual("RIFF"u8)
            && header.AsSpan(8, 4).SequenceEqual("WEBP"u8);
        var isPdf = extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase)
            && bytesRead >= 5 && header.AsSpan(0, 5).SequenceEqual("%PDF-"u8);
        return isJpeg || isPng || isWebp || isPdf;
    }

    private void SetPendingNotificationCounts(AdminDashboardDto dashboard)
    {
        var pendingUsers = dashboard.Users.Count(user => user.Status == Dawab.Domain.Enums.UserStatus.Pending);
        var pendingCycles = dashboard.Cycles.Count(cycle => cycle.Status == Dawab.Domain.Enums.CycleStatus.Pending);
        var pendingInvestments = dashboard.Investments.Count(investment => investment.Status == Dawab.Domain.Enums.InvestmentStatus.PendingApproval);
        var pendingPayouts = dashboard.InvestorPayouts.Count(payout => !payout.IsTransferred);

        ViewData["AdminPendingUsers"] = pendingUsers;
        ViewData["AdminPendingCycles"] = pendingCycles;
        ViewData["AdminPendingInvestments"] = pendingInvestments;
        ViewData["AdminPendingPayouts"] = pendingPayouts;
        ViewData["AdminNotificationCount"] = pendingUsers + pendingCycles + pendingInvestments + pendingPayouts;
    }

    private IActionResult RedirectToDashboardTab(string? tab)
    {
        var validTabs = new[] { "overview", "users", "cycles", "animals", "monitoring", "investments", "payouts", "insurance" };
        var selectedTab = validTabs.Contains(tab, StringComparer.Ordinal) ? tab : "overview";
        return RedirectToAction(nameof(Dashboard), new { tab = selectedTab });
    }

    private IActionResult RedirectAfterCycleReview(string? returnUrl, string? tab)
    {
        return !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? Redirect(returnUrl)
            : RedirectToDashboardTab(tab);
    }

    private Guid GetCurrentAdminId()
    {
        return Guid.Parse(HttpContext.Session.GetString("UserId")!);
    }
}
