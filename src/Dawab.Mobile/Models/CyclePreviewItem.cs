namespace Dawab.Mobile.Models;

public sealed class CyclePreviewItem
{
    public Guid Id { get; init; }
    public string AnimalType { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string ContractNumber { get; init; } = string.Empty;
    public string BreederName { get; init; } = string.Empty;
    public string Governorate { get; init; } = string.Empty;
    public decimal BreederRating { get; init; }
    public int TotalHeads { get; init; }
    public int AvailableHeads { get; init; }
    public decimal PricePerHead { get; init; }
    public decimal FundingGoal { get; init; }
    public decimal CurrentFunding { get; init; }
    public int ExpectedDurationDays { get; init; }
    public string ExpectedReturnRange { get; init; } = string.Empty;
    public decimal InitialWeightKg { get; init; }
    public decimal TargetWeightKg { get; init; }
    public bool IsBarnInsured { get; init; }
    public string Summary { get; init; } = string.Empty;

    public int FundingPercentage => FundingGoal > 0
        ? (int)Math.Min(100, Math.Round((CurrentFunding / FundingGoal) * 100))
        : 0;

    public double FundingProgressRatio => FundingGoal > 0
        ? (double)Math.Min(1m, CurrentFunding / FundingGoal)
        : 0d;

    public decimal RemainingFunding => Math.Max(0, FundingGoal - CurrentFunding);
    public string PricePerHeadFormatted => $"{PricePerHead:N0} ج.م";
    public string FundingGoalFormatted => $"{FundingGoal:N0} ج.م";
    public string RemainingFundingFormatted => $"{RemainingFunding:N0} ج.م";
    public string DurationFormatted => $"{ExpectedDurationDays} يوم";
    public string WeightRangeFormatted => $"{InitialWeightKg:N0} - {TargetWeightKg:N0} كجم";
    public string HeadsAvailabilityFormatted => $"{AvailableHeads} من {TotalHeads} رأس متاح";
}

public sealed class ProtectionPillarItem
{
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Badge { get; init; } = string.Empty;
    public string IconGlyph { get; init; } = string.Empty;
}
