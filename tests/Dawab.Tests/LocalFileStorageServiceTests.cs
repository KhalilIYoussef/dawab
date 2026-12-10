using Dawab.Infrastructure.Services;

namespace Dawab.Tests;

public class LocalFileStorageServiceTests
{
    [Fact]
    public async Task SavePrivateFileAsync_StoresSupportedFileAndRetrievesItsContentType()
    {
        var storage = new LocalFileStorageService();
        var folder = $"test-{Guid.NewGuid():N}";
        try
        {
            var storedPath = await storage.SavePrivateFileAsync(
                new MemoryStream([1, 2, 3]), "identity.PNG", folder);

            var file = await storage.GetPrivateFileAsync(storedPath);

            Assert.StartsWith($"private-uploads/{folder}/", storedPath, StringComparison.Ordinal);
            Assert.NotNull(file);
            Assert.Equal("image/png", file.ContentType);
            Assert.Equal("document.png", file.FileName);
            using var reader = new MemoryStream();
            await file.Content.CopyToAsync(reader);
            Assert.Equal(new byte[] { 1, 2, 3 }, reader.ToArray());
            await file.Content.DisposeAsync();
        }
        finally
        {
            var path = Path.Combine(Directory.GetCurrentDirectory(), "App_Data", "private-uploads", folder);
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
    }

    [Theory]
    [InlineData("document.exe")]
    [InlineData("document.txt")]
    public async Task SavePrivateFileAsync_RejectsUnsupportedExtensions(string fileName)
    {
        var storage = new LocalFileStorageService();
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            storage.SavePrivateFileAsync(new MemoryStream([1]), fileName, $"test-{Guid.NewGuid():N}"));

        Assert.Equal("نوع الملف الخاص غير مدعوم.", exception.Message);
    }

    [Fact]
    public async Task SaveFileAsync_CreatesUniquePublicFilesAndDeleteRemovesOnlySelectedFile()
    {
        var storage = new LocalFileStorageService();
        var folder = $"test-{Guid.NewGuid():N}";
        try
        {
            var first = await storage.SaveFileAsync(new MemoryStream([1]), "receipt.jpg", folder);
            var second = await storage.SaveFileAsync(new MemoryStream([2]), "receipt.jpg", folder);

            Assert.NotEqual(first, second);
            Assert.StartsWith($"/uploads/{folder}/", first, StringComparison.Ordinal);
            Assert.True(await storage.DeletePublicUploadAsync(first));
            Assert.False(await storage.DeletePublicUploadAsync(first));
            Assert.False(File.Exists(Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", first.TrimStart('/').Replace('/', Path.DirectorySeparatorChar))));
            Assert.True(File.Exists(Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", second.TrimStart('/').Replace('/', Path.DirectorySeparatorChar))));
        }
        finally
        {
            var path = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", folder);
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("/uploads/../App_Data/private-uploads/secret.pdf")]
    [InlineData("https://example.test/file.jpg")]
    public async Task GetPrivateFileAsync_ReturnsNullForInvalidOrMissingReferences(string relativePath)
    {
        var storage = new LocalFileStorageService();

        var file = await storage.GetPrivateFileAsync(relativePath);

        Assert.Null(file);
    }

    [Fact]
    public async Task CopyPublicUploadToPrivateAsync_CopiesThenAllowsRemovingOriginal()
    {
        var storage = new LocalFileStorageService();
        var folder = $"test-{Guid.NewGuid():N}";
        var publicFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", folder);
        Directory.CreateDirectory(publicFolder);
        var publicPath = $"/uploads/{folder}/legacy.pdf";
        var diskPath = Path.Combine(publicFolder, "legacy.pdf");
        await File.WriteAllBytesAsync(diskPath, [4, 5, 6]);
        try
        {
            var privatePath = await storage.CopyPublicUploadToPrivateAsync(publicPath, folder);

            Assert.NotNull(privatePath);
            Assert.True(await storage.DeletePublicUploadAsync(publicPath));
            Assert.False(File.Exists(diskPath));
            var privateFile = await storage.GetPrivateFileAsync(privatePath!);
            Assert.NotNull(privateFile);
            using var content = new MemoryStream();
            await privateFile.Content.CopyToAsync(content);
            Assert.Equal(new byte[] { 4, 5, 6 }, content.ToArray());
            await privateFile.Content.DisposeAsync();
        }
        finally
        {
            if (Directory.Exists(publicFolder))
            {
                Directory.Delete(publicFolder, recursive: true);
            }
            var privateFolder = Path.Combine(Directory.GetCurrentDirectory(), "App_Data", "private-uploads", folder);
            if (Directory.Exists(privateFolder))
            {
                Directory.Delete(privateFolder, recursive: true);
            }
        }
    }
}
