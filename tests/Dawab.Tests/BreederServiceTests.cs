using Dawab.Application.Common.Interfaces;
using Dawab.Application.DTOs.CycleLogs;
using Dawab.Application.DTOs.Cycles;
using Dawab.Domain.Entities;
using Dawab.Domain.Enums;
using Dawab.Infrastructure.Data;
using Dawab.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace Dawab.Tests;

public class BreederServiceTests
{
    [Fact]
    public async Task GetDashboardDataAsync_MapsBreederProfileAndCycleTotals()
    {
        await using var context = CreateContext();
        var breeder = new User
        {
            Id = Guid.NewGuid(),
            Name = "Test breeder",
            Phone = "01012345678",
            PasswordHash = "hash",
            Role = UserRole.Breeder,
            Status = UserStatus.Active,
            BreederProfile = new BreederProfile
            {
                FarmName = "Green farm",
                Governorate = "الشرقية",
                AvailableSpace = 7,
                SpaceLimit = 12,
                Rating = 4.5m,
                PhysicalPapersVerified = true
            },
            KycDocument = new KycDocument { IsVerified = true }
        };
        context.Users.Add(breeder);
        await context.SaveChangesAsync();
        var cycles = new List<CycleDto>
        {
            new() { Id = Guid.NewGuid(), BreederId = breeder.Id, Status = CycleStatus.Active, CurrentFunding = 1_500m },
            new() { Id = Guid.NewGuid(), BreederId = breeder.Id, Status = CycleStatus.Funding, CurrentFunding = 2_500m },
            new() { Id = Guid.NewGuid(), BreederId = breeder.Id, Status = CycleStatus.Completed, CurrentFunding = 3_000m }
        };
        var cycleService = new StubCycleService(cycles);
        var service = new BreederService(context, cycleService, new StubMonitoringService(), new StubFileStorageService());

        var dashboard = await service.GetDashboardDataAsync(breeder.Id);

        Assert.Equal(breeder.Id, dashboard.Breeder.Id);
        Assert.Equal("Green farm", dashboard.Breeder.FarmName);
        Assert.Equal("الشرقية", dashboard.Breeder.Governorate);
        Assert.True(dashboard.Breeder.IsKycVerified);
        Assert.True(dashboard.Breeder.PhysicalPapersVerified);
        Assert.Equal(1, dashboard.ActiveCyclesCount);
        Assert.Equal(7, dashboard.AvailableSpace);
        Assert.Equal(12, dashboard.SpaceLimit);
        Assert.Equal(4.5m, dashboard.Rating);
        Assert.Equal(7_000m, dashboard.TotalRaisedFunds);
        Assert.Equal(1, cycleService.BreederCyclesCalls);
        Assert.Equal(breeder.Id, cycleService.LastBreederId);
    }

    [Fact]
    public async Task GetDashboardDataAsync_RequiresExistingBreederId()
    {
        await using var context = CreateContext();
        var service = new BreederService(context, new StubCycleService(new()), new StubMonitoringService(), new StubFileStorageService());

        var missingIdException = await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetDashboardDataAsync(null));
        var unknownBreederException = await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetDashboardDataAsync(Guid.NewGuid()));

        Assert.Equal("يجب تحديد حساب المربي لعرض لوحة التحكم.", missingIdException.Message);
        Assert.Equal("لم يتم العثور على حساب المربي.", unknownBreederException.Message);
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private sealed class StubCycleService(List<CycleDto> cycles) : ICycleService
    {
        public int BreederCyclesCalls { get; private set; }
        public Guid LastBreederId { get; private set; }
        public Task<List<CycleDto>> GetBreederCyclesAsync(Guid breederId)
        {
            BreederCyclesCalls++;
            LastBreederId = breederId;
            return Task.FromResult(cycles);
        }
        public Task<List<AnimalDto>> GetAvailableAnimalsAsync() => throw new NotImplementedException();
        public Task<List<CycleDto>> GetAllCyclesAsync(CycleStatus? status = null) => throw new NotImplementedException();
        public Task<CycleDto?> GetCycleByIdAsync(Guid id) => throw new NotImplementedException();
        public Task<CycleDto> CreateCycleAsync(Guid breederId, CreateCycleDto dto) => throw new NotImplementedException();
        public Task<bool> ApproveCycleAsync(Guid cycleId, Guid adminId) => throw new NotImplementedException();
        public Task<bool> StartProductionAsync(Guid cycleId) => throw new NotImplementedException();
        public Task<bool> RejectCycleAsync(Guid cycleId, Guid adminId, string? reason) => throw new NotImplementedException();
    }

    private sealed class StubMonitoringService : IMonitoringService
    {
        public Task<CycleLogDto> AddDailyLogAsync(Guid cycleId, CreateCycleLogDto dto) => throw new NotImplementedException();
        public Task<List<CycleLogDto>> GetCycleTimelineAsync(Guid cycleId) => throw new NotImplementedException();
    }

    private sealed class StubFileStorageService : IFileStorageService
    {
        public Task<string> SaveFileAsync(Stream fileStream, string fileName, string folder) => throw new NotImplementedException();
        public Task<string> SavePrivateFileAsync(Stream fileStream, string fileName, string folder) => throw new NotImplementedException();
        public Task<StoredPrivateFile?> GetPrivateFileAsync(string relativePath) => throw new NotImplementedException();
        public Task<string?> CopyPublicUploadToPrivateAsync(string publicUrl, string folder) => throw new NotImplementedException();
        public Task<bool> DeletePublicUploadAsync(string publicUrl) => throw new NotImplementedException();
        public Task<bool> DeleteFileAsync(string relativePath) => throw new NotImplementedException();
    }
}
