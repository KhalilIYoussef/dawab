using Dawab.Application.DTOs.CycleLogs;
using Dawab.Domain.Enums;
using Dawab.Infrastructure.Data;
using Dawab.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace Dawab.Tests;

public class MonitoringServiceTests
{
    [Fact]
    public async Task AddDailyLogAsync_PersistsAndReturnsFeedVeterinaryAndImageDetails()
    {
        await using var context = CreateContext();
        var cycleId = Guid.NewGuid();
        var service = new MonitoringService(context);

        var result = await service.AddDailyLogAsync(cycleId, new CreateCycleLogDto
        {
            CycleId = cycleId,
            CurrentWeight = 42.5m,
            FoodSummary = "علف صباحي ومسائي",
            WaterLiters = 18,
            Notes = "الحالة مستقرة",
            FeedItems = new List<FeedItemDto>
            {
                new() { Category = FeedCategory.Energy, ItemName = "ذرة", Quantity = 5m, Unit = "كجم" }
            },
            VetRecords = new List<VetRecordDto>
            {
                new() { RecordType = VetRecordType.Vaccine, Title = "تحصين دوري", Dosage = "2 مل", Notes = "الجرعة الأولى" }
            },
            ImageUrls = new List<string> { "/uploads/logs/cattle.jpg" }
        });

        var savedLog = await context.CycleLogs
            .Include(log => log.FeedItems)
            .Include(log => log.VetRecords)
            .Include(log => log.Images)
            .SingleAsync();
        Assert.Equal(cycleId, result.CycleId);
        Assert.Equal(42.5m, result.CurrentWeight);
        Assert.Equal("علف صباحي ومسائي", result.FoodSummary);
        Assert.Equal(18, result.WaterLiters);
        Assert.Equal("الحالة مستقرة", result.Notes);
        Assert.Single(result.FeedItems);
        Assert.Equal("ذرة", result.FeedItems[0].ItemName);
        Assert.Single(result.VetRecords);
        Assert.Equal("تحصين دوري", result.VetRecords[0].Title);
        Assert.Equal("/uploads/logs/cattle.jpg", Assert.Single(result.ImageUrls));
        Assert.Equal(1, savedLog.FeedItems.Count);
        Assert.Equal(1, savedLog.VetRecords.Count);
        Assert.Equal(1, savedLog.Images.Count);
    }

    [Fact]
    public async Task AddDailyLogAsync_WhenFoodSummaryIsMissing_UsesRoutineSummary()
    {
        await using var context = CreateContext();
        var service = new MonitoringService(context);

        var result = await service.AddDailyLogAsync(Guid.NewGuid(), new CreateCycleLogDto());

        Assert.Equal("تغذية روتينية", result.FoodSummary);
        Assert.Empty(result.FeedItems);
        Assert.Empty(result.VetRecords);
        Assert.Empty(result.ImageUrls);
    }

    [Fact]
    public async Task GetCycleTimelineAsync_ReturnsLogsNewestFirstWithRelatedData()
    {
        await using var context = CreateContext();
        var cycleId = Guid.NewGuid();
        context.CycleLogs.AddRange(
            new Dawab.Domain.Entities.CycleLog
            {
                CycleId = cycleId,
                LogDate = new DateTime(2026, 12, 1),
                FoodSummary = "الأقدم"
            },
            new Dawab.Domain.Entities.CycleLog
            {
                CycleId = cycleId,
                LogDate = new DateTime(2026, 12, 2),
                FoodSummary = "الأحدث",
                Images = { new Dawab.Domain.Entities.CycleLogImage { ImageUrl = "/uploads/new.jpg" } }
            });
        await context.SaveChangesAsync();
        var service = new MonitoringService(context);

        var timeline = await service.GetCycleTimelineAsync(cycleId);

        Assert.Equal(new[] { "الأحدث", "الأقدم" }, timeline.Select(log => log.FoodSummary));
        Assert.Equal("/uploads/new.jpg", Assert.Single(timeline[0].ImageUrls));
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }
}
