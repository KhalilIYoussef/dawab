using Dawab.Application.Common.Interfaces;
using Dawab.Application.DTOs.Cycles;
using Dawab.Application.DTOs.CycleLogs;
using Dawab.Domain.Enums;
using Dawab.Web.Filters;
using Dawab.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Dawab.Web.Controllers;

[RequireRole(UserRole.Breeder)]
public class BreederController : Controller
{
    private readonly IBreederService _breederService;
    private readonly ICycleService _cycleService;
    private readonly IApplicationDbContext _context;
    private readonly IFileStorageService _fileStorageService;

    public BreederController(
        IBreederService breederService,
        ICycleService cycleService,
        IApplicationDbContext context,
        IFileStorageService fileStorageService)
    {
        _breederService = breederService;
        _cycleService = cycleService;
        _context = context;
        _fileStorageService = fileStorageService;
    }

    [HttpGet]
    public async Task<IActionResult> Dashboard(string? cycleStatus)
    {
        var breederId = GetCurrentBreederId();
        var model = await _breederService.GetDashboardDataAsync(breederId);
        var selectedStatus = Enum.TryParse<CycleStatus>(cycleStatus, true, out var parsedStatus)
            && Enum.IsDefined(typeof(CycleStatus), parsedStatus)
                ? parsedStatus
                : (CycleStatus?)null;
        ViewData["CycleStatus"] = selectedStatus?.ToString();
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> ActiveCycles()
    {
        var model = await _breederService.GetDashboardDataAsync(GetCurrentBreederId());
        model.Cycles = model.Cycles
            .Where(cycle => cycle.Status == CycleStatus.Active)
            .ToList();

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> CreateCycle()
    {
        var breederId = GetCurrentBreederId();
        var model = new CreateCycleViewModel
        {
            Animals = await _cycleService.GetAvailableAnimalsAsync(),
            AvailableSpace = await _context.BreederProfiles
                .Where(profile => profile.UserId == breederId)
                .Select(profile => profile.AvailableSpace)
                .FirstOrDefaultAsync()
        };
        if (model.Animals.Count == 0)
        {
            TempData["ErrorMessage"] = "لا توجد أنواع حيوانات متاحة حالياً. يرجى التواصل مع الإدارة.";
            return RedirectToAction("Dashboard");
        }

        model.AnimalId = model.Animals[0].Id;
        model.InitialWeight = model.Animals[0].DefaultInitialWeight;
        model.TargetWeight = model.Animals[0].DefaultTargetWeight;
        model.StartPricePerHead = model.Animals[0].DefaultPricePerHead;
        model.ExpectedDurationDays = model.Animals[0].DefaultDurationDays;
        model.AnimalRegistrationNumbers = new List<string> { string.Empty };
        model.AnimalAgeMonths = new List<int?> { null };
        model.AnimalGenders = new List<AnimalGender?> { null };
        model.Stages = new List<FatteningStageDto>();
        model.VaccineNames = new List<string>();
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(27 * 1024 * 1024)]
    public async Task<IActionResult> CreateCycle(CreateCycleViewModel model, IFormFile? imageFile, List<IFormFile>? contractImages)
    {
        var breederId = GetCurrentBreederId();
        model.Animals = await _cycleService.GetAvailableAnimalsAsync();
        model.AvailableSpace = await _context.BreederProfiles
            .Where(profile => profile.UserId == breederId)
            .Select(profile => profile.AvailableSpace)
            .FirstOrDefaultAsync();
        if (model.Animals.Count == 0)
        {
            TempData["ErrorMessage"] = "لا توجد أنواع حيوانات متاحة حالياً. يرجى التواصل مع الإدارة.";
            return RedirectToAction("Dashboard");
        }

        model.Stages ??= new List<FatteningStageDto>();
        model.VaccineNames ??= new List<string>();
        model.AnimalRegistrationNumbers ??= new List<string>();
        model.AnimalAgeMonths ??= new List<int?>();
        model.AnimalGenders ??= new List<AnimalGender?>();
        contractImages ??= new List<IFormFile>();

        for (var index = 0; index < model.Stages.Count; index++)
        {
            if (string.IsNullOrWhiteSpace(model.Stages[index]?.StageName))
            {
                ModelState.Remove($"Stages[{index}].StageName");
            }
        }
        for (var index = 0; index < model.VaccineNames.Count; index++)
        {
            if (string.IsNullOrWhiteSpace(model.VaccineNames[index]))
            {
                ModelState.Remove($"VaccineNames[{index}]");
            }
        }

        if (model.TotalHeads > model.AvailableSpace)
        {
            ModelState.AddModelError(nameof(model.TotalHeads), $"السعة المتاحة في المزرعة هي {model.AvailableSpace} رأس فقط.");
        }

        if (contractImages.Count is < 1 or > 8)
        {
            ModelState.AddModelError(string.Empty, "ارفع من صورة واحدة إلى 8 صور لصفحات العقد الموقّع.");
        }
        else
        {
            foreach (var contractImage in contractImages)
            {
                if (contractImage.Length == 0 || contractImage.Length > 2_500_000 || !await IsSupportedCycleImageAsync(contractImage))
                {
                    ModelState.AddModelError(string.Empty, "كل صفحة عقد يجب أن تكون JPG أو PNG أو WebP صالحة وبحجم لا يتجاوز 2.5 ميجابايت.");
                    break;
                }
            }
        }

        if (imageFile == null || imageFile.Length == 0)
        {
            ModelState.AddModelError(string.Empty, "يجب إرفاق صورة للحيوانات عند إنشاء دورة التسمين.");
        }
        else if (imageFile.Length > 5 * 1024 * 1024 || !await IsSupportedCycleImageAsync(imageFile))
        {
            ModelState.AddModelError(string.Empty, "يجب أن تكون الصورة ملف JPG أو PNG أو WebP صالحاً وبحجم لا يتجاوز 5 ميجابايت.");
        }
        if (!model.Animals.Any(animal => animal.Id == model.AnimalId))
        {
            ModelState.AddModelError(nameof(model.AnimalId), "نوع الحيوان لم يعد متاحاً. اختر نوعاً نشطاً من القائمة.");
        }

        if (!ModelState.IsValid)
        {
            var validationMessages = ModelState.Values
                .SelectMany(value => value.Errors)
                .Select(error => error.ErrorMessage)
                .Where(message => !string.IsNullOrWhiteSpace(message))
                .Distinct()
                .ToList();
            TempData["ErrorMessage"] = validationMessages.Count > 0
                ? string.Join(" ", validationMessages)
                : "راجع الحقول المطلوبة وتأكد من إدخال القيم والأرقام بصيغة صحيحة.";
            return View(model);
        }

        var dto = new CreateCycleDto
        {
            AnimalId = model.AnimalId,
            InitialWeight = model.InitialWeight,
            TargetWeight = model.TargetWeight,
            TotalHeads = model.TotalHeads,
            StartPricePerHead = model.StartPricePerHead,
            FundingGoal = model.StartPricePerHead * model.TotalHeads,
            ExpectedDurationDays = model.ExpectedDurationDays,
            Description = model.Description,
            IsBarnInsured = model.IsBarnInsured,
            AnimalRegistrationNumbers = model.AnimalRegistrationNumbers,
            Stages = model.Stages.Where(stage => stage != null && !string.IsNullOrWhiteSpace(stage.StageName)).Select((stage, index) =>
            {
                stage.StageOrder = index + 1;
                return stage;
            }).ToList(),
            AnimalAgeMonths = model.AnimalAgeMonths,
            AnimalGenders = model.AnimalGenders,
            VaccineNames = model.VaccineNames.Where(vaccine => !string.IsNullOrWhiteSpace(vaccine)).ToList()
        };

        var contractStreams = contractImages
            .Select(file => (Stream: file.OpenReadStream(), FileName: file.FileName))
            .ToList();
        try
        {
            CycleDto createdCycle;
            if (imageFile is { Length: > 0 })
            {
                await using var stream = imageFile.OpenReadStream();
                createdCycle = await _breederService.CreateCycleAsync(breederId, dto, stream, imageFile.FileName, contractStreams);
            }
            else
            {
                createdCycle = await _breederService.CreateCycleAsync(breederId, dto, null, null, contractStreams);
            }

            TempData["SuccessMessage"] = "تم إرسال طلب الدورة بنجاح، ورقم العقد أُنشئ تلقائيًا. الدورة الآن قيد المراجعة.";
            return RedirectToAction("Details", "Cycles", new { id = createdCycle.Id });
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            TempData["ErrorMessage"] = ex.Message;
            return View(model);
        }
        finally
        {
            foreach (var contractStream in contractStreams)
            {
                await contractStream.Stream.DisposeAsync();
            }
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(27 * 1024 * 1024)]
    public async Task<IActionResult> UploadCycleContract(Guid cycleId, List<IFormFile>? contractImages)
    {
        var breederId = GetCurrentBreederId();
        var cycle = await _context.Cycles
            .Include(item => item.ContractDocuments)
            .SingleOrDefaultAsync(item => item.Id == cycleId && item.BreederId == breederId);
        if (cycle == null || cycle.Status != CycleStatus.Pending || cycle.ContractDocuments.Count > 0)
        {
            return NotFound();
        }

        contractImages ??= new List<IFormFile>();
        if (contractImages.Count is < 1 or > 8)
        {
            TempData["ErrorMessage"] = "ارفع من صورة واحدة إلى 8 صور لصفحات العقد.";
            return RedirectToAction("Details", "Cycles", new { id = cycleId });
        }

        foreach (var contractImage in contractImages)
        {
            if (contractImage.Length == 0 || contractImage.Length > 2_500_000 || !await IsSupportedCycleImageAsync(contractImage))
            {
                TempData["ErrorMessage"] = "كل صفحة عقد يجب أن تكون JPG أو PNG أو WebP صالحة وبحجم لا يتجاوز 2.5 ميجابايت.";
                return RedirectToAction("Details", "Cycles", new { id = cycleId });
            }
        }

        for (var index = 0; index < contractImages.Count; index++)
        {
            await using var stream = contractImages[index].OpenReadStream();
            var fileUrl = await _fileStorageService.SavePrivateFileAsync(stream, contractImages[index].FileName, "cycle-contracts");
            cycle.ContractDocuments.Add(new Dawab.Domain.Entities.CycleContractDocument
            {
                PageNumber = index + 1,
                FileUrl = fileUrl
            });
        }

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "تم رفع العقد وإرفاق صفحاته بالدورة لإرسالها للمراجعة.";
        return RedirectToAction("Details", "Cycles", new { id = cycleId });
    }

    // HTMX: Open Add Log Modal
    [HttpGet]
    public async Task<IActionResult> AddLogModal(Guid cycleId)
    {
        var cycles = await _cycleService.GetBreederCyclesAsync(GetCurrentBreederId());
        if (!cycles.Any(cycle => cycle.Id == cycleId))
        {
            return NotFound();
        }

        var model = new AddDailyLogViewModel { CycleId = cycleId };
        return PartialView("_AddLogModalPartial", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitLog(AddDailyLogViewModel model)
    {
        var dto = new CreateCycleLogDto
        {
            CycleId = model.CycleId,
            CurrentWeight = model.CurrentWeight,
            WaterLiters = model.WaterLiters,
            Notes = model.GeneralNotes,
            FoodSummary = $"علف مركز: {model.FeedConcentrateKg} كجم، مواد خشنة: {model.RoughageKg} كجم"
        };

        if (model.FeedConcentrateKg > 0)
            dto.FeedItems.Add(new FeedItemDto { Category = FeedCategory.Energy, ItemName = "علف مركز", Quantity = model.FeedConcentrateKg, Unit = "كجم" });
        if (model.RoughageKg > 0)
            dto.FeedItems.Add(new FeedItemDto { Category = FeedCategory.Roughage, ItemName = "مواد خشنة (سيلاج/تبن)", Quantity = model.RoughageKg, Unit = "كجم" });

        if (!string.IsNullOrEmpty(model.VaccineApplied))
            dto.VetRecords.Add(new VetRecordDto { RecordType = VetRecordType.Vaccine, Title = model.VaccineApplied });
        if (!string.IsNullOrEmpty(model.TreatmentApplied))
            dto.VetRecords.Add(new VetRecordDto { RecordType = VetRecordType.Treatment, Title = model.TreatmentApplied });

        await _breederService.AddDailyLogAsync(GetCurrentBreederId(), dto);
        TempData["SuccessMessage"] = "تم تسجيل التقرير اليومي بنجاح!";
        return RedirectToAction("Dashboard");
    }

    private static async Task<bool> IsSupportedCycleImageAsync(IFormFile imageFile)
    {
        var extension = Path.GetExtension(imageFile.FileName);
        await using var stream = imageFile.OpenReadStream();
        var header = new byte[12];
        var bytesRead = await stream.ReadAsync(header);
        return (extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
                || extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
                && bytesRead >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF
            || extension.Equals(".png", StringComparison.OrdinalIgnoreCase)
                && bytesRead >= 8
                && header.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })
            || extension.Equals(".webp", StringComparison.OrdinalIgnoreCase)
                && bytesRead >= 12
                && header.AsSpan(0, 4).SequenceEqual("RIFF"u8)
                && header.AsSpan(8, 4).SequenceEqual("WEBP"u8);
    }

    private Guid GetCurrentBreederId()
    {
        return Guid.Parse(HttpContext.Session.GetString("UserId")!);
    }
}
