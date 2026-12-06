using Dawab.Application.Common.Interfaces;

namespace Dawab.Infrastructure.Services;

public class LocalFileStorageService : IFileStorageService
{
    private readonly string _baseUploadsPath;
    private readonly string _privateUploadsPath;

    private static readonly IReadOnlyDictionary<string, string> PrivateContentTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp",
        [".pdf"] = "application/pdf"
    };

    public LocalFileStorageService()
    {
        _baseUploadsPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads");
        _privateUploadsPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "App_Data", "private-uploads"));
        Directory.CreateDirectory(_baseUploadsPath);
        Directory.CreateDirectory(_privateUploadsPath);
    }

    public async Task<string> SaveFileAsync(Stream fileStream, string fileName, string folder)
    {
        var targetFolder = Path.Combine(_baseUploadsPath, folder);
        if (!Directory.Exists(targetFolder))
        {
            Directory.CreateDirectory(targetFolder);
        }

        var uniqueFileName = $"{Guid.NewGuid():N}_{Path.GetFileName(fileName)}";
        var fullPath = Path.Combine(targetFolder, uniqueFileName);

        using (var outputStream = new FileStream(fullPath, FileMode.Create))
        {
            await fileStream.CopyToAsync(outputStream);
        }

        return $"/uploads/{folder}/{uniqueFileName}";
    }

    public async Task<string> SavePrivateFileAsync(Stream fileStream, string fileName, string folder)
    {
        var extension = Path.GetExtension(fileName);
        if (!PrivateContentTypes.ContainsKey(extension))
        {
            throw new InvalidOperationException("نوع الملف الخاص غير مدعوم.");
        }

        var safeFolder = folder.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
        var targetFolder = GetPrivatePath(safeFolder);
        Directory.CreateDirectory(targetFolder);

        var storedFileName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        var fullPath = GetPrivatePath(Path.Combine(safeFolder, storedFileName));
        await using var outputStream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        await fileStream.CopyToAsync(outputStream);

        return $"private-uploads/{safeFolder.Replace(Path.DirectorySeparatorChar, '/')}/{storedFileName}";
    }

    public async Task<string?> CopyPublicUploadToPrivateAsync(string publicUrl, string folder)
    {
        var sourcePath = GetPublicUploadPath(publicUrl);
        if (!File.Exists(sourcePath))
        {
            return null;
        }

        await using var sourceStream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        return await SavePrivateFileAsync(sourceStream, sourcePath, folder);
    }

    public Task<bool> DeletePublicUploadAsync(string publicUrl)
    {
        var filePath = GetPublicUploadPath(publicUrl);
        if (!File.Exists(filePath))
        {
            return Task.FromResult(false);
        }

        File.Delete(filePath);
        return Task.FromResult(true);
    }

    public Task<StoredPrivateFile?> GetPrivateFileAsync(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || !relativePath.StartsWith("private-uploads/", StringComparison.Ordinal))
        {
            return Task.FromResult<StoredPrivateFile?>(null);
        }

        var relativeFilePath = relativePath["private-uploads/".Length..].Replace('/', Path.DirectorySeparatorChar);
        var fullPath = GetPrivatePath(relativeFilePath);
        if (!File.Exists(fullPath))
        {
            return Task.FromResult<StoredPrivateFile?>(null);
        }

        var extension = Path.GetExtension(fullPath);
        if (!PrivateContentTypes.TryGetValue(extension, out var contentType))
        {
            return Task.FromResult<StoredPrivateFile?>(null);
        }

        Stream content = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        var file = new StoredPrivateFile(content, contentType, $"document{extension.ToLowerInvariant()}");
        return Task.FromResult<StoredPrivateFile?>(file);
    }

    private string GetPublicUploadPath(string publicUrl)
    {
        const string publicUploadPrefix = "/uploads/";
        if (string.IsNullOrWhiteSpace(publicUrl) || !publicUrl.StartsWith(publicUploadPrefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("مسار الملف ليس ضمن مجلد الرفع العام.");
        }

        var relativePath = publicUrl[publicUploadPrefix.Length..].Replace('/', Path.DirectorySeparatorChar);
        var uploadsRoot = Path.GetFullPath(_baseUploadsPath);
        var fullPath = Path.GetFullPath(Path.Combine(uploadsRoot, relativePath));
        var pathPrefix = uploadsRoot.EndsWith(Path.DirectorySeparatorChar)
            ? uploadsRoot
            : uploadsRoot + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(pathPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("مسار الملف خارج مجلد الرفع العام.");
        }

        return fullPath;
    }

    private string GetPrivatePath(string relativePath)
    {
        var fullPath = Path.GetFullPath(Path.Combine(_privateUploadsPath, relativePath));
        var pathPrefix = _privateUploadsPath.EndsWith(Path.DirectorySeparatorChar)
            ? _privateUploadsPath
            : _privateUploadsPath + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(pathPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("مسار الملف خارج مجلد التخزين الخاص.");
        }

        return fullPath;
    }

    public Task<bool> DeleteFileAsync(string relativePath)
    {
        try
        {
            var cleanedPath = relativePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            var fullPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", cleanedPath);

            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
                return Task.FromResult(true);
            }
            return Task.FromResult(false);
        }
        catch
        {
            return Task.FromResult(false);
        }
    }
}
