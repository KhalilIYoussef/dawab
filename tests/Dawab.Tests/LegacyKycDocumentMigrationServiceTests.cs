using Dawab.Application.Common.Interfaces;
using Dawab.Domain.Entities;
using Dawab.Domain.Enums;
using Dawab.Infrastructure.Data;
using Dawab.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dawab.Tests;

public class LegacyKycDocumentMigrationServiceTests
{
    [Fact]
    public async Task MigrateAsync_MigratesSharedKycReferenceOnceAndDeletesPublicOriginal()
    {
        await using var context = CreateContext();
        var user = CreateUser();
        user.KycDocument = new KycDocument
        {
            IdCardFrontUrl = "/uploads/kyc/front.jpg",
            IdCardBackUrl = "/uploads/kyc/front.jpg"
        };
        context.Users.Add(user);
        context.KycDocuments.Add(user.KycDocument);
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService { MigratedPath = "private-uploads/kyc/id-cards/front.jpg" };
        var service = new LegacyKycDocumentMigrationService(context, storage, NullLogger<LegacyKycDocumentMigrationService>.Instance);

        await service.MigrateAsync();

        Assert.Equal("private-uploads/kyc/id-cards/front.jpg", user.KycDocument.IdCardFrontUrl);
        Assert.Equal("private-uploads/kyc/id-cards/front.jpg", user.KycDocument.IdCardBackUrl);
        Assert.Equal(new[] { "/uploads/kyc/front.jpg" }, storage.CopiedPublicUrls);
        Assert.Equal(new[] { "/uploads/kyc/front.jpg" }, storage.DeletedPublicUrls);
    }

    [Fact]
    public async Task MigrateAsync_LeavesMissingPublicReferenceAndDoesNotDeleteIt()
    {
        await using var context = CreateContext();
        var user = CreateUser();
        user.KycDocument = new KycDocument { IdCardFrontUrl = "/uploads/missing/front.jpg" };
        context.Users.Add(user);
        context.KycDocuments.Add(user.KycDocument);
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService();
        var service = new LegacyKycDocumentMigrationService(context, storage, NullLogger<LegacyKycDocumentMigrationService>.Instance);

        await service.MigrateAsync();

        Assert.Equal("/uploads/missing/front.jpg", user.KycDocument.IdCardFrontUrl);
        Assert.Empty(storage.DeletedPublicUrls);
        Assert.Equal(new[] { "/uploads/missing/front.jpg" }, storage.CopiedPublicUrls);
    }

    [Fact]
    public async Task MigrateAsync_LeavesAlreadyPrivateDocumentsUnchanged()
    {
        await using var context = CreateContext();
        var user = CreateUser();
        user.KycDocument = new KycDocument { IdCardFrontUrl = "private-uploads/kyc/front.jpg" };
        context.Users.Add(user);
        context.KycDocuments.Add(user.KycDocument);
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService();
        var service = new LegacyKycDocumentMigrationService(context, storage, NullLogger<LegacyKycDocumentMigrationService>.Instance);

        await service.MigrateAsync();

        Assert.Equal("private-uploads/kyc/front.jpg", user.KycDocument.IdCardFrontUrl);
        Assert.Empty(storage.CopiedPublicUrls);
        Assert.Empty(storage.DeletedPublicUrls);
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static User CreateUser() => new()
    {
        Id = Guid.NewGuid(),
        Name = "Test breeder",
        Phone = Guid.NewGuid().ToString("N"),
        PasswordHash = "hash",
        Role = UserRole.Breeder,
        Status = UserStatus.Active
    };

    private sealed class StubFileStorageService : IFileStorageService
    {
        public string? MigratedPath { get; init; }
        public List<string> CopiedPublicUrls { get; } = new();
        public List<string> DeletedPublicUrls { get; } = new();

        public Task<string?> CopyPublicUploadToPrivateAsync(string publicUrl, string folder)
        {
            CopiedPublicUrls.Add(publicUrl);
            return Task.FromResult(MigratedPath);
        }

        public Task<bool> DeletePublicUploadAsync(string publicUrl)
        {
            DeletedPublicUrls.Add(publicUrl);
            return Task.FromResult(true);
        }

        public Task<string> SaveFileAsync(Stream fileStream, string fileName, string folder) => throw new NotImplementedException();
        public Task<string> SavePrivateFileAsync(Stream fileStream, string fileName, string folder) => throw new NotImplementedException();
        public Task<StoredPrivateFile?> GetPrivateFileAsync(string relativePath) => Task.FromResult<StoredPrivateFile?>(null);
        public Task<bool> DeleteFileAsync(string relativePath) => Task.FromResult(false);
    }
}
