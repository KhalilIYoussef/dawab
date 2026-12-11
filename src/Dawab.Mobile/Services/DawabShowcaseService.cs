using Dawab.Mobile.Models;

namespace Dawab.Mobile.Services;

public interface IDawabShowcaseService
{
    IReadOnlyList<CyclePreviewItem> GetShowcaseCycles();
    IReadOnlyList<ProtectionPillarItem> GetProtectionPillars();
    (decimal EstimatedProfit, decimal EstimatedTotalReturn) EstimateReturn(decimal capital, int durationDays);
}

public sealed class DawabShowcaseService : IDawabShowcaseService
{
    private static readonly CyclePreviewItem[] Cycles =
    [
        new()
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111101"),
            AnimalType = "عجول بقري فريزيان للتسمين",
            Category = "عجول",
            ContractNumber = "DWB-2026-104",
            BreederName = "مزرعة الخير المتكاملة",
            Governorate = "البحيرة",
            BreederRating = 4.9m,
            TotalHeads = 40,
            AvailableHeads = 11,
            PricePerHead = 38500m,
            FundingGoal = 1540000m,
            CurrentFunding = 1116500m,
            ExpectedDurationDays = 150,
            ExpectedReturnRange = "22% - 26%",
            InitialWeightKg = 230m,
            TargetWeightKg = 445m,
            IsBarnInsured = true,
            Summary = "دورة تسمين عالية الكفاءة تحت إشراف بيطري أسبوعي وتحصينات معتمدة، مع تغطية تأمينية مزدوجة للعنبر والقطيع."
        },
        new()
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111102"),
            AnimalType = "أغنام برقي ممتازة",
            Category = "أغنام",
            ContractNumber = "DWB-2026-118",
            BreederName = "مزارع الوادي الأخضر",
            Governorate = "مطروح",
            BreederRating = 4.8m,
            TotalHeads = 120,
            AvailableHeads = 34,
            PricePerHead = 9200m,
            FundingGoal = 1104000m,
            CurrentFunding = 791200m,
            ExpectedDurationDays = 120,
            ExpectedReturnRange = "19% - 23%",
            InitialWeightKg = 28m,
            TargetWeightKg = 54m,
            IsBarnInsured = true,
            Summary = "قطيع برقي مختار بعناية مع برنامج تغذية متوازن وتوثيق رقمي يومي للأوزان ومعدلات التحويل."
        },
        new()
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111103"),
            AnimalType = "جاموس تسمين محسن",
            Category = "جاموس",
            ContractNumber = "DWB-2026-127",
            BreederName = "مزرعة الدلتا الحديثة",
            Governorate = "الدقهلية",
            BreederRating = 4.7m,
            TotalHeads = 25,
            AvailableHeads = 7,
            PricePerHead = 42000m,
            FundingGoal = 1050000m,
            CurrentFunding = 756000m,
            ExpectedDurationDays = 180,
            ExpectedReturnRange = "24% - 28%",
            InitialWeightKg = 250m,
            TargetWeightKg = 480m,
            IsBarnInsured = true,
            Summary = "دورة تسمين جاموسي بعقود موثقة وإدارة أعلاف مركزة وتقارير دورية للمستثمرين طوال فترة الدورة."
        }
    ];

    private static readonly ProtectionPillarItem[] Pillars =
    [
        new()
        {
            Title = "تأمين شامل مزدوج",
            Description = "تغطية تأمينية على حياة الحيوان ضد النفوق والأمراض الوبائية بالإضافة إلى تأمين الحظائر والمخاطر التشغيلية.",
            Badge = "حماية 100%",
            IconGlyph = UraniumUI.Icons.MaterialSymbols.MaterialRounded.Shield
        },
        new()
        {
            Title = "عقود إلكترونية موثقة",
            Description = "تنظيم كامل للعلاقة بين المستثمر والمربي وفق ضوابط الشريعة الإسلامية وبعقود رقمية معتمدة برقم مرجعي.",
            Badge = "متوافق مع الشريعة",
            IconGlyph = UraniumUI.Icons.MaterialSymbols.MaterialRounded.Verified_user
        },
        new()
        {
            Title = "إشراف بيطري وميداني",
            Description = "زيارات بيطرية دورية وتحديثات أوزان وفواتير أعلاف مسجلة لمتابعة أداء الدورة بشفافية تامة.",
            Badge = "متابعة مستمرة",
            IconGlyph = UraniumUI.Icons.MaterialSymbols.MaterialRounded.Pets
        }
    ];

    public IReadOnlyList<CyclePreviewItem> GetShowcaseCycles() => Cycles;

    public IReadOnlyList<ProtectionPillarItem> GetProtectionPillars() => Pillars;

    public (decimal EstimatedProfit, decimal EstimatedTotalReturn) EstimateReturn(decimal capital, int durationDays)
    {
        if (capital <= 0 || durationDays <= 0)
        {
            return (0m, 0m);
        }

        // Baseline illustrative annual yield aligned with Dawab's 22%-28% cycle projection.
        var cycleYieldRate = durationDays switch
        {
            <= 120 => 0.21m,
            <= 150 => 0.24m,
            _ => 0.26m
        };

        var profit = Math.Round(capital * cycleYieldRate, 0, MidpointRounding.AwayFromZero);
        return (profit, capital + profit);
    }
}
