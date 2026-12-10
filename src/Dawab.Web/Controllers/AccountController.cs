using Dawab.Application.Common.Interfaces;
using Dawab.Domain.Entities;
using Dawab.Domain.Enums;
using Dawab.Web.Filters;
using Dawab.Web.ViewModels;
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

    [HttpGet]
    public IActionResult ChangePassword()
    {
        return View(new ChangePasswordViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!Guid.TryParse(HttpContext.Session.GetString("UserId"), out var userId))
        {
            return RedirectToAction("Login", "Auth");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _context.Users.SingleOrDefaultAsync(account => account.Id == userId);
        if (user == null)
        {
            HttpContext.Session.Clear();
            TempData["ErrorMessage"] = "تعذر العثور على الحساب الحالي. يرجى تسجيل الدخول مرة أخرى.";
            return RedirectToAction("Login", "Auth");
        }

        if (!BCrypt.Net.BCrypt.Verify(model.CurrentPassword, user.PasswordHash))
        {
            ModelState.AddModelError(nameof(model.CurrentPassword), "كلمة المرور الحالية غير صحيحة.");
            return View(model);
        }

        if (BCrypt.Net.BCrypt.Verify(model.NewPassword, user.PasswordHash))
        {
            ModelState.AddModelError(nameof(model.NewPassword), "اختر كلمة مرور مختلفة عن الحالية.");
            return View(model);
        }

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(model.NewPassword);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "تم تغيير كلمة المرور بنجاح.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> UpdateProfileSettings(
        string? name,
        string? phone,
        string? farmName,
        string? governorate,
        string? farmAddress,
        IFormFile? profilePicture)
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

        var identityVerified = IsProfileIdentityVerified(user);
        if (identityVerified
            && ((!string.IsNullOrWhiteSpace(name) && !string.Equals(name.Trim(), user.Name, StringComparison.Ordinal))
                || (!string.IsNullOrWhiteSpace(phone) && !string.Equals(phone.Trim(), user.Phone, StringComparison.Ordinal))))
        {
            TempData["ErrorMessage"] = "تم اعتماد بيانات الهوية من الإدارة ولا يمكن تعديل الاسم أو رقم الهاتف بعد المراجعة.";
            return RedirectToAction(nameof(Profile));
        }

        if (!identityVerified)
        {
            name = name?.Trim() ?? string.Empty;
            phone = phone?.Trim() ?? string.Empty;
            if (!System.Text.RegularExpressions.Regex.IsMatch(name, @"^[\u0600-\u06FFa-zA-Z\s\.'-]{3,100}$"))
            {
                TempData["ErrorMessage"] = "الاسم يجب أن يكون من 3 إلى 100 حرف، وبصيغة صحيحة.";
                return RedirectToAction(nameof(Profile));
            }
            if (!System.Text.RegularExpressions.Regex.IsMatch(phone, @"^01[0125][0-9]{8}$"))
            {
                TempData["ErrorMessage"] = "أدخل رقم هاتف مصري صحيحاً.";
                return RedirectToAction(nameof(Profile));
            }
            if (await _context.Users.AnyAsync(account => account.Id != user.Id && account.Phone == phone))
            {
                TempData["ErrorMessage"] = "رقم الهاتف مسجل بالفعل لحساب آخر.";
                return RedirectToAction(nameof(Profile));
            }
        }

        if (farmName?.Length > 120 || governorate?.Length > 50 || farmAddress?.Length > 500)
        {
            TempData["ErrorMessage"] = "تحقق من بيانات المزرعة؛ اسم المزرعة حتى 120 حرفاً والمحافظة 50 حرفاً والعنوان 500 حرف.";
            return RedirectToAction(nameof(Profile));
        }

        string? previousPicture = null;
        if (profilePicture is { Length: > 0 })
        {
            if (profilePicture.Length > 5 * 1024 * 1024 || !await IsSupportedImageAsync(profilePicture))
            {
                TempData["ErrorMessage"] = "الصورة الشخصية يجب أن تكون JPG أو PNG أو WebP صالحة، وبحجم لا يتجاوز 5 ميجابايت.";
                return RedirectToAction(nameof(Profile));
            }

            await using var stream = profilePicture.OpenReadStream();
            previousPicture = user.ProfilePictureUrl;
            user.ProfilePictureUrl = await _fileStorage.SaveFileAsync(stream, profilePicture.FileName, "profile-pictures");
        }

        if (!identityVerified)
        {
            user.Name = name!;
            user.Phone = phone!;
            HttpContext.Session.SetString("UserName", user.Name);
        }

        if (user.Role == UserRole.Breeder)
        {
            user.BreederProfile ??= new BreederProfile { UserId = user.Id };
            user.BreederProfile.FarmName = string.IsNullOrWhiteSpace(farmName) ? null : farmName.Trim();
            user.BreederProfile.Governorate = string.IsNullOrWhiteSpace(governorate) ? null : governorate.Trim();
            user.BreederProfile.Address = string.IsNullOrWhiteSpace(farmAddress) ? null : farmAddress.Trim();
        }

        await _context.SaveChangesAsync();
        if (previousPicture?.StartsWith("/uploads/", StringComparison.Ordinal) == true)
        {
            await _fileStorage.DeletePublicUploadAsync(previousPicture);
        }

        TempData["SuccessMessage"] = "تم تحديث بيانات الملف الشخصي بنجاح.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(25 * 1024 * 1024)]
    public async Task<IActionResult> SubmitBreederDocuments(
        string nationalId,
        IFormFile? ibanDocument,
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

        if (IsProfileIdentityVerified(user))
        {
            TempData["ErrorMessage"] = "اعتمدت الإدارة مستنداتك وبيانات هويتك؛ لا يمكن تعديل الرقم القومي أو المستندات بعد المراجعة.";
            return RedirectToAction(nameof(Profile));
        }

        nationalId = nationalId?.Trim() ?? string.Empty;
        if (!System.Text.RegularExpressions.Regex.IsMatch(nationalId, @"^[0-9]{14}$"))
        {
            TempData["ErrorMessage"] = "الرقم القومي يجب أن يتكون من 14 رقماً.";
            return RedirectToAction(nameof(Profile));
        }

        var uploaded = new IFormFile?[]
        {
            ibanDocument, idCardFront, idCardBack, criminalRecord, farmDocuments, agriculturalCard, contractDocument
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
            || contractDocument is not { Length: > 0 } && string.IsNullOrWhiteSpace(currentProfile?.ContractUrl)
            || ibanDocument is not { Length: > 0 } && string.IsNullOrWhiteSpace(currentKyc?.IbanDocumentUrl))
        {
            TempData["ErrorMessage"] = "أرفق مستند IBAN معتمدًا من البنك، وصورة وجهي البطاقة، والفيش الجنائي، ومستندات المزرعة وبطاقة الحيازة وعقد التمليك لإرسال ملف التوثيق.";
            return RedirectToAction(nameof(Profile));
        }

        user.KycDocument ??= new KycDocument { UserId = user.Id, IsVerified = false };
        user.BreederProfile ??= new BreederProfile { UserId = user.Id };
        user.KycDocument.NationalId = nationalId;
        user.KycDocument.IsVerified = false;
        user.KycDocument.RejectionReason = null;
        user.KycDocument.ReviewedAt = null;
        user.KycDocument.ReviewedBy = null;

        if (ibanDocument is { Length: > 0 })
        {
            await using var stream = ibanDocument.OpenReadStream();
            user.KycDocument.IbanDocumentUrl = await _fileStorage.SavePrivateFileAsync(stream, ibanDocument.FileName, "kyc/bank-iban");
        }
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
            "IbanProof" => user.KycDocument?.IbanDocumentUrl,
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

    private static bool IsProfileIdentityVerified(User user)
    {
        return user.Status == UserStatus.Active || user.KycDocument?.IsVerified == true;
    }

    private async Task<IActionResult> GetDocumentResultAsync(string? path)
    {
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

    private static async Task<bool> IsSupportedImageAsync(IFormFile file)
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
        return isJpeg || isPng || isWebp;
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
