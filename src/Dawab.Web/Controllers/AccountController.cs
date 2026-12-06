using Dawab.Application.Common.Interfaces;
using Dawab.Domain.Common;
using Dawab.Domain.Entities;
using Dawab.Domain.Enums;
using Dawab.Web.Filters;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Dawab.Web.Controllers;

[RequireRole(UserRole.Admin, UserRole.Breeder, UserRole.Investor)]
public class AccountController : Controller
{
    private readonly IApplicationDbContext _context;
    private readonly IFileStorageService _fileStorage;

    public AccountController(IApplicationDbContext context, IFileStorageService fileStorage)
    {
        _context = context;
        _fileStorage = fileStorage;
    }

    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        if (!Guid.TryParse(HttpContext.Session.GetString("UserId"), out var userId))
        {
            return RedirectToAction("Login", "Auth");
        }

        var user = await _context.Users
            .Include(account => account.BreederProfile)
            .Include(account => account.KycDocument)
            .SingleOrDefaultAsync(account => account.Id == userId);

        if (user == null)
        {
            HttpContext.Session.Clear();
            TempData["ErrorMessage"] = "تعذر العثور على الحساب الحالي. يرجى تسجيل الدخول مرة أخرى.";
            return RedirectToAction("Login", "Auth");
        }

        return View(user);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(25 * 1024 * 1024)]
    public async Task<IActionResult> SubmitBreederDocuments(
        string nationalId,
        string iban,
        IFormFile? idCardFront,
        IFormFile? idCardBack,
        IFormFile? criminalRecord,
        IFormFile? farmDocuments,
        IFormFile? agriculturalCard,
        IFormFile? contractDocument)
    {
        if (!Guid.TryParse(HttpContext.Session.GetString("UserId"), out var userId))
        {
            return RedirectToAction("Login", "Auth");
        }

        var user = await _context.Users
            .Include(account => account.KycDocument)
            .Include(account => account.BreederProfile)
            .SingleOrDefaultAsync(account => account.Id == userId && account.Role == UserRole.Breeder);

        if (user == null)
        {
            return NotFound();
        }

        nationalId = nationalId?.Trim() ?? string.Empty;
        iban = iban?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!System.Text.RegularExpressions.Regex.IsMatch(nationalId, @"^[0-9]{14}$"))
        {
            TempData["ErrorMessage"] = "الرقم القومي يجب أن يتكون من 14 رقماً.";
            return RedirectToAction(nameof(Profile));
        }

        if (!EgyptianIbanValidator.IsValid(iban))
        {
            TempData["ErrorMessage"] = "رقم IBAN المصري غير صالح؛ تحقق من EG ورقم التحقق وطول 29 خانة.";
            return RedirectToAction(nameof(Profile));
        }

        var uploaded = new IFormFile?[]
        {
            idCardFront, idCardBack, criminalRecord, farmDocuments, agriculturalCard, contractDocument
        };
        if (uploaded.Any(file => file is { Length: > 5 * 1024 * 1024 })
            || uploaded.Sum(file => file?.Length ?? 0) > 20 * 1024 * 1024)
        {
            TempData["ErrorMessage"] = "حجم كل مستند يجب ألا يتجاوز 5 ميجابايت وإجمالي الملفات 20 ميجابايت.";
            return RedirectToAction(nameof(Profile));
        }

        foreach (var file in uploaded.Where(file => file is { Length: > 0 }))
        {
            if (!await IsSupportedDocumentAsync(file!))
            {
                TempData["ErrorMessage"] = "أحد الملفات ليس JPG أو PNG أو WebP أو PDF صالحاً. أعد اختيار المستندات.";
                return RedirectToAction(nameof(Profile));
            }
        }

        var currentKyc = user.KycDocument;
        var currentProfile = user.BreederProfile;
        if (idCardFront is not { Length: > 0 } && string.IsNullOrWhiteSpace(currentKyc?.IdCardFrontUrl)
            || idCardBack is not { Length: > 0 } && string.IsNullOrWhiteSpace(currentKyc?.IdCardBackUrl)
            || criminalRecord is not { Length: > 0 } && string.IsNullOrWhiteSpace(currentProfile?.CriminalRecordUrl)
            || farmDocuments is not { Length: > 0 } && string.IsNullOrWhiteSpace(currentProfile?.FarmDocumentsUrl)
            || agriculturalCard is not { Length: > 0 } && string.IsNullOrWhiteSpace(currentProfile?.AgriculturalCardUrl)
            || contractDocument is not { Length: > 0 } && string.IsNullOrWhiteSpace(currentProfile?.ContractUrl))
        {
            TempData["ErrorMessage"] = "أرفق صورة وجهي البطاقة والفيش الجنائي ومستندات المزرعة وبطاقة الحيازة وعقد التمليك لإرسال ملف التوثيق.";
            return RedirectToAction(nameof(Profile));
        }

        user.KycDocument ??= new KycDocument { UserId = user.Id, IsVerified = false };
        user.BreederProfile ??= new BreederProfile { UserId = user.Id };
        user.KycDocument.NationalId = nationalId;
        user.KycDocument.Iban = iban;
        user.KycDocument.IsVerified = false;
        user.KycDocument.RejectionReason = null;
        user.KycDocument.ReviewedAt = null;
        user.KycDocument.ReviewedBy = null;

        if (idCardFront is { Length: > 0 })
        {
            await using var stream = idCardFront.OpenReadStream();
            user.KycDocument.IdCardFrontUrl = await _fileStorage.SavePrivateFileAsync(stream, idCardFront.FileName, "kyc/id-cards");
        }
        if (idCardBack is { Length: > 0 })
        {
            await using var stream = idCardBack.OpenReadStream();
            user.KycDocument.IdCardBackUrl = await _fileStorage.SavePrivateFileAsync(stream, idCardBack.FileName, "kyc/id-cards");
        }
        if (criminalRecord is { Length: > 0 })
        {
            await using var stream = criminalRecord.OpenReadStream();
            user.BreederProfile.CriminalRecordUrl = await _fileStorage.SavePrivateFileAsync(stream, criminalRecord.FileName, "kyc/criminal-records");
        }
        if (farmDocuments is { Length: > 0 })
        {
            await using var stream = farmDocuments.OpenReadStream();
            var url = await _fileStorage.SavePrivateFileAsync(stream, farmDocuments.FileName, "kyc/farm-documents");
            user.BreederProfile.FarmDocumentsUrl = url;
            user.KycDocument.FarmDocumentsUrl = url;
        }
        if (agriculturalCard is { Length: > 0 })
        {
            await using var stream = agriculturalCard.OpenReadStream();
            var url = await _fileStorage.SavePrivateFileAsync(stream, agriculturalCard.FileName, "kyc/agricultural-cards");
            user.BreederProfile.AgriculturalCardUrl = url;
            user.KycDocument.AgriculturalCardUrl = url;
        }
        if (contractDocument is { Length: > 0 })
        {
            await using var stream = contractDocument.OpenReadStream();
            var url = await _fileStorage.SavePrivateFileAsync(stream, contractDocument.FileName, "kyc/contracts");
            user.BreederProfile.ContractUrl = url;
            user.KycDocument.ContractUrl = url;
        }

        user.BreederProfile.PhysicalPapersSent = true;
        user.BreederProfile.PhysicalPapersVerified = false;
        user.BreederProfile.VerifiedAt = null;
        user.Status = UserStatus.Pending;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "تم حفظ وإرسال مستندات التوثيق كاملة للمراجعة. ستظهر للإدارة الآن.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpGet]
    public async Task<IActionResult> Document(string documentType, Guid? userId = null)
    {
        if (!Guid.TryParse(HttpContext.Session.GetString("UserId"), out var currentUserId))
        {
            return RedirectToAction("Login", "Auth");
        }

        var isAdmin = HttpContext.Session.GetString("UserRole") == UserRole.Admin.ToString();
        var ownerId = userId ?? currentUserId;
        if (ownerId != currentUserId && !isAdmin)
        {
            return Forbid();
        }

        var user = await _context.Users
            .Include(account => account.KycDocument)
            .Include(account => account.BreederProfile)
            .SingleOrDefaultAsync(account => account.Id == ownerId);
        if (user == null)
        {
            return NotFound();
        }

        var path = documentType switch
        {
            "IdCardFront" => user.KycDocument?.IdCardFrontUrl,
            "IdCardBack" => user.KycDocument?.IdCardBackUrl,
            "CriminalRecord" => user.BreederProfile?.CriminalRecordUrl,
            "FarmDocuments" => user.BreederProfile?.FarmDocumentsUrl,
            "AgriculturalCard" => user.BreederProfile?.AgriculturalCardUrl,
            "Contract" => user.BreederProfile?.ContractUrl ?? user.KycDocument?.ContractUrl,
            _ => null
        };
        return await GetDocumentResultAsync(path);
    }

    private async Task<IActionResult> GetDocumentResultAsync(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return NotFound();
        }

        if (path.StartsWith("/uploads/", StringComparison.Ordinal))
        {
            return Redirect(path);
        }

        var file = await _fileStorage.GetPrivateFileAsync(path);
        if (file == null)
        {
            return NotFound();
        }

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(file.Content, file.ContentType);
    }

    private static async Task<bool> IsSupportedDocumentAsync(IFormFile file)
    {
        await using var stream = file.OpenReadStream();
        var header = new byte[12];
        var bytesRead = await stream.ReadAsync(header);
        var extension = Path.GetExtension(file.FileName);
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
}
