namespace Dawab.Application.Common.Interfaces;

public interface IFileStorageService
{
    Task<string> SaveFileAsync(Stream fileStream, string fileName, string folder);
    Task<string> SavePrivateFileAsync(Stream fileStream, string fileName, string folder);
    Task<StoredPrivateFile?> GetPrivateFileAsync(string relativePath);
    Task<string?> CopyPublicUploadToPrivateAsync(string publicUrl, string folder);
    Task<bool> DeletePublicUploadAsync(string publicUrl);
    Task<bool> DeleteFileAsync(string relativePath);
}
