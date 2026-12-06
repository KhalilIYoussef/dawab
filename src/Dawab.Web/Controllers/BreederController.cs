using Dawab.Application.Common.Interfaces;
using Dawab.Application.DTOs.Cycles;
using Dawab.Application.DTOs.CycleLogs;
using Dawab.Domain.Enums;
using Dawab.Web.Filters;
using Dawab.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace Dawab.Web.Controllers;

[RequireRole(UserRole.Breeder)]
public class BreederController : Controller
{
    private readonly IBreederService _breederService;
    private readonly ICycleService _cycleService;

    public BreederController(IBreederService breederService, ICycleService cycleService)
    {
        _breederService = breederService;
        _cycleService = cycleService;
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
        var model = new CreateCycleViewModel
        {
            Animals = await _cycleService.GetAvailableAnimalsAsync()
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
        model.Stages = new List<FatteningStageDto> { new() };
        model.VaccineNames = new List<string> { string.Empty };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> CreateCycle(CreateCycleViewModel model, IFormFile? imageFile)
    {
        var breederId = GetCurrentBreederId();
        model.Animals = await _cycleService.GetAvailableAnimalsAsync();
        if (model.Animals.Count == 0)
        {
            TempData["ErrorMessage"] = "لا توجد أنواع حيوانات متاحة حالياً. يرجى التواصل مع الإدارة.";
            return RedirectToAction("Dashboard");
        }

        model.Stages ??= new List<FatteningStageDto>();
        model.VaccineNames ??= new List<string>();
        model.AnimalRegistrationNumbers ??= new List<string>();
        model.AnimalAgeMonths ??= new List<int?>();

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
            Stages = model.Stages.Where(stage => !string.IsNullOrWhiteSpace(stage.StageName)).Select((stage, index) =>
            {
                stage.StageOrder = index + 1;
                return stage;
            }).ToList(),
            AnimalAgeMonths = model.AnimalAgeMonths,
            VaccineNames = model.VaccineNames.Where(vaccine => !string.IsNullOrWhiteSpace(vaccine)).ToList()
        };

        if (imageFile is { Length: > 0 })
        {
            await using var stream = imageFile.OpenReadStream();
            await _breederService.CreateCycleAsync(breederId, dto, stream, imageFile.FileName);
        }
        else
        {
            await _breederService.CreateCycleAsync(breederId, dto, null, null);
        }
        TempData["SuccessMessage"] = "تم إرسال الأوراق وطلب الدورة بنجاح. أصبحت الدورة في حالة «قيد المراجعة» وستظهر للإدارة فوراً للاعتماد أو طلب التعديلات.";
        return RedirectToAction("Dashboard");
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
