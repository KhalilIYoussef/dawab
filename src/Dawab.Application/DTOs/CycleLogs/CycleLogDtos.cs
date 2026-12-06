using Dawab.Domain.Enums;

namespace Dawab.Application.DTOs.CycleLogs;

public class CreateCycleLogDto
{
    public Guid CycleId { get; set; }
    public decimal? CurrentWeight { get; set; }
    public string? FoodSummary { get; set; }
    public int? WaterLiters { get; set; }
    public string? Notes { get; set; }
    public List<FeedItemDto> FeedItems { get; set; } = new();
    public List<VetRecordDto> VetRecords { get; set; } = new();
    public List<string> ImageUrls { get; set; } = new();
}

public class CycleLogDto
{
    public Guid Id { get; set; }
    public Guid CycleId { get; set; }
    public DateTime LogDate { get; set; }
    public decimal? CurrentWeight { get; set; }
    public string FoodSummary { get; set; } = string.Empty;
    public int? WaterLiters { get; set; }
    public string? Notes { get; set; }
    public List<FeedItemDto> FeedItems { get; set; } = new();
    public List<VetRecordDto> VetRecords { get; set; } = new();
    public List<string> ImageUrls { get; set; } = new();
}

public class FeedItemDto
{
    public FeedCategory Category { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = string.Empty;
}

public class VetRecordDto
{
    public VetRecordType RecordType { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Dosage { get; set; }
    public string? Notes { get; set; }
}
