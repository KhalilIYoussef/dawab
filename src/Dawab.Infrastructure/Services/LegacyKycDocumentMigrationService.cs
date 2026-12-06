using Dawab.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Dawab.Infrastructure.Services;

public sealed class LegacyKycDocumentMigrationService
{
    private readonly IApplicationDbContext _context;
    private readonly IFileStorageService _fileStorage;
    private readonly ILogger<LegacyKycDocumentMigrationService> _logger;

    public LegacyKycDocumentMigrationService(
        IApplicationDbContext context,
        IFileStorageService fileStorage,
        ILogger<LegacyKycDocumentMigrationService> logger)
    {
        _context = context;
        _fileStorage = fileStorage;
        _logger = logger;
    }

    public async Task MigrateAsync(CancellationToken cancellationToken = default)
    {
        var users = await _context.Users
            .Include(user => user.KycDocument)
            .Include(user => user.BreederProfile)
            .Where(user =>
                (user.KycDocument != null
                    && ((user.KycDocument.IdCardFrontUrl != null && user.KycDocument.IdCardFrontUrl.StartsWith("/uploads/"))
                        || (user.KycDocument.IdCardBackUrl != null && user.KycDocument.IdCardBackUrl.StartsWith("/uploads/"))
                        || (user.KycDocument.FarmDocumentsUrl != null && user.KycDocument.FarmDocumentsUrl.StartsWith("/uploads/"))
                        || (user.KycDocument.AgriculturalCardUrl != null && user.KycDocument.AgriculturalCardUrl.StartsWith("/uploads/"))
                        || (user.KycDocument.ContractUrl != null && user.KycDocument.ContractUrl.StartsWith("/uploads/"))))
                || (user.BreederProfile != null
                    && ((user.BreederProfile.CriminalRecordUrl != null && user.BreederProfile.CriminalRecordUrl.StartsWith("/uploads/"))
                        || (user.BreederProfile.FarmDocumentsUrl != null && user.BreederProfile.FarmDocumentsUrl.StartsWith("/uploads/"))
                        || (user.BreederProfile.AgriculturalCardUrl != null && user.BreederProfile.AgriculturalCardUrl.StartsWith("/uploads/"))
                        || (user.BreederProfile.ContractUrl != null && user.BreederProfile.ContractUrl.StartsWith("/uploads/")))))
            .ToListAsync(cancellationToken);

        foreach (var user in users)
        {
            var migratedPaths = new Dictionary<string, string>(StringComparer.Ordinal);
            var originalPaths = new HashSet<string>(StringComparer.Ordinal);

            async Task<string?> MigratePathAsync(string? path, string folder)
            {
                if (string.IsNullOrWhiteSpace(path) || !path.StartsWith("/uploads/", StringComparison.Ordinal))
                {
                    return path;
                }

                if (migratedPaths.TryGetValue(path, out var migratedPath))
                {
                    return migratedPath;
                }

                var privatePath = await _fileStorage.CopyPublicUploadToPrivateAsync(path, folder);
                if (privatePath == null)
                {
                    _logger.LogWarning("A legacy KYC document for user {UserId} is missing; the public reference will remain inaccessible.", user.Id);
                    return path;
                }

                migratedPaths.Add(path, privatePath);
                originalPaths.Add(path);
                return privatePath;
            }

            if (user.KycDocument != null)
            {
                user.KycDocument.IdCardFrontUrl = await MigratePathAsync(user.KycDocument.IdCardFrontUrl, "kyc/id-cards");
                user.KycDocument.IdCardBackUrl = await MigratePathAsync(user.KycDocument.IdCardBackUrl, "kyc/id-cards");
                user.KycDocument.FarmDocumentsUrl = await MigratePathAsync(user.KycDocument.FarmDocumentsUrl, "kyc/farm-documents");
                user.KycDocument.AgriculturalCardUrl = await MigratePathAsync(user.KycDocument.AgriculturalCardUrl, "kyc/agricultural-cards");
                user.KycDocument.ContractUrl = await MigratePathAsync(user.KycDocument.ContractUrl, "kyc/contracts");
            }

            if (user.BreederProfile != null)
            {
                user.BreederProfile.CriminalRecordUrl = await MigratePathAsync(user.BreederProfile.CriminalRecordUrl, "kyc/criminal-records");
                user.BreederProfile.FarmDocumentsUrl = await MigratePathAsync(user.BreederProfile.FarmDocumentsUrl, "kyc/farm-documents");
                user.BreederProfile.AgriculturalCardUrl = await MigratePathAsync(user.BreederProfile.AgriculturalCardUrl, "kyc/agricultural-cards");
                user.BreederProfile.ContractUrl = await MigratePathAsync(user.BreederProfile.ContractUrl, "kyc/contracts");
            }

            if (migratedPaths.Count == 0)
            {
                continue;
            }

            await _context.SaveChangesAsync(cancellationToken);
            foreach (var originalPath in originalPaths)
            {
                if (!await _fileStorage.DeletePublicUploadAsync(originalPath))
                {
                    _logger.LogWarning("A migrated legacy KYC document for user {UserId} could not be removed from public uploads.", user.Id);
                }
            }
        }
    }
}
