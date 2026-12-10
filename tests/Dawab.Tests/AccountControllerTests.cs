using Dawab.Application.Common.Interfaces;
using Dawab.Domain.Entities;
using Dawab.Domain.Enums;
using Dawab.Infrastructure.Data;
using Dawab.Web.Controllers;
using Dawab.Web.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;

namespace Dawab.Tests;

public class AccountControllerTests
{
    [Fact]
    public async Task ChangePasswordAsync_WithCorrectCurrentPasswordPersistsNewPassword()
    {
        await using var context = CreateContext();
        var user = CreateUser();
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword("CurrentPass1!");
        context.Users.Add(user);
        await context.SaveChangesAsync();
        var controller = CreateController(context, new StubFileStorageService(), user.Id);

        var result = await controller.ChangePassword(new ChangePasswordViewModel
        {
            CurrentPassword = "CurrentPass1!",
            NewPassword = "NewPassword2!",
            ConfirmNewPassword = "NewPassword2!"
        });

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Profile", redirect.ActionName);
        Assert.True(BCrypt.Net.BCrypt.Verify("NewPassword2!", user.PasswordHash));
        Assert.False(BCrypt.Net.BCrypt.Verify("CurrentPass1!", user.PasswordHash));
        Assert.Contains("SuccessMessage", controller.TempData.Keys);
    }

    [Fact]
    public async Task ChangePasswordAsync_WithIncorrectCurrentPasswordDoesNotChangePassword()
    {
        await using var context = CreateContext();
        var user = CreateUser();
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword("CurrentPass1!");
        context.Users.Add(user);
        await context.SaveChangesAsync();
        var originalHash = user.PasswordHash;
        var controller = CreateController(context, new StubFileStorageService(), user.Id);

        var result = await controller.ChangePassword(new ChangePasswordViewModel
        {
            CurrentPassword = "WrongPass1!",
            NewPassword = "NewPassword2!",
            ConfirmNewPassword = "NewPassword2!"
        });

        Assert.IsType<ViewResult>(result);
        Assert.Equal(originalHash, user.PasswordHash);
        Assert.Contains(controller.ModelState[nameof(ChangePasswordViewModel.CurrentPassword)]!.Errors,
            error => error.ErrorMessage == "كلمة المرور الحالية غير صحيحة.");
    }

    [Fact]
    public async Task ChangePasswordAsync_RejectsReusingCurrentPassword()
    {
        await using var context = CreateContext();
        var user = CreateUser();
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword("CurrentPass1!");
        context.Users.Add(user);
        await context.SaveChangesAsync();
        var originalHash = user.PasswordHash;
        var controller = CreateController(context, new StubFileStorageService(), user.Id);

        var result = await controller.ChangePassword(new ChangePasswordViewModel
        {
            CurrentPassword = "CurrentPass1!",
            NewPassword = "CurrentPass1!",
            ConfirmNewPassword = "CurrentPass1!"
        });

        Assert.IsType<ViewResult>(result);
        Assert.Equal(originalHash, user.PasswordHash);
        Assert.Contains(controller.ModelState[nameof(ChangePasswordViewModel.NewPassword)]!.Errors,
            error => error.ErrorMessage == "اختر كلمة مرور مختلفة عن الحالية.");
    }

    [Fact]
    public async Task ChangePasswordAsync_WithoutSessionRedirectsToLogin()
    {
        await using var context = CreateContext();
        var controller = CreateController(context, new StubFileStorageService());

        var result = await controller.ChangePassword(new ChangePasswordViewModel());

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Login", redirect.ActionName);
        Assert.Equal("Auth", redirect.ControllerName);
    }

    [Fact]
    public async Task UpdateProfileSettingsAsync_WithValidImageUpdatesProfileAndReplacesOldPublicImage()
    {
        await using var context = CreateContext();
        var user = CreateUser();
        user.ProfilePictureUrl = "/uploads/profile-pictures/old.jpg";
        context.Users.Add(user);
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService();
        var controller = CreateController(context, storage, user.Id);
        var png = CreateFile("avatar.png", "profilePicture", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        var result = await controller.UpdateProfileSettings(
            "  New Name  ", "  01012345678  ", null, null, null, png);

        AssertProfileRedirect(result);
        Assert.Equal("New Name", user.Name);
        Assert.Equal("01012345678", user.Phone);
        Assert.Equal("/uploads/profile-pictures/avatar.png", user.ProfilePictureUrl);
        Assert.Equal("New Name", controller.HttpContext.Session.GetString("UserName"));
        Assert.Equal("profile-pictures", Assert.Single(storage.PublicSaveFolders));
        Assert.Equal("/uploads/profile-pictures/old.jpg", Assert.Single(storage.DeletedPublicUrls));
        Assert.Contains("SuccessMessage", controller.TempData.Keys);
    }

    [Fact]
    public async Task UpdateProfileSettingsAsync_RejectsImageWithMismatchedExtensionAndSignature()
    {
        await using var context = CreateContext();
        var user = CreateUser();
        context.Users.Add(user);
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService();
        var controller = CreateController(context, storage, user.Id);
        var fakePng = CreateFile("avatar.png", "profilePicture", [1, 2, 3, 4, 5, 6, 7, 8]);

        var result = await controller.UpdateProfileSettings(
            "Test User", user.Phone, null, null, null, fakePng);

        AssertProfileRedirect(result);
        Assert.Null(user.ProfilePictureUrl);
        Assert.Empty(storage.PublicSaveFolders);
        Assert.Contains("ErrorMessage", controller.TempData.Keys);
    }

    [Fact]
    public async Task UpdateProfileSettingsAsync_RejectsImagesLargerThanFiveMegabytes()
    {
        await using var context = CreateContext();
        var user = CreateUser();
        context.Users.Add(user);
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService();
        var controller = CreateController(context, storage, user.Id);
        var oversizedImage = CreateSizedFile("avatar.png", "profilePicture", 5 * 1024 * 1024 + 1);

        var result = await controller.UpdateProfileSettings(
            "Test User", user.Phone, null, null, null, oversizedImage);

        AssertProfileRedirect(result);
        Assert.Null(user.ProfilePictureUrl);
        Assert.Empty(storage.PublicSaveFolders);
        Assert.Contains("ErrorMessage", controller.TempData.Keys);
    }

    [Fact]
    public async Task UpdateProfileSettingsAsync_DoesNotAllowVerifiedIdentityChanges()
    {
        await using var context = CreateContext();
        var user = CreateUser();
        user.Status = UserStatus.Active;
        user.Name = "Verified User";
        context.Users.Add(user);
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService();
        var controller = CreateController(context, storage, user.Id);

        var result = await controller.UpdateProfileSettings(
            "Changed Name", "01099999999", null, null, null, null);

        AssertProfileRedirect(result);
        Assert.Equal("Verified User", user.Name);
        Assert.Equal("01012345678", user.Phone);
        Assert.Contains("ErrorMessage", controller.TempData.Keys);
    }

    [Fact]
    public async Task SubmitBreederDocumentsAsync_RejectsInvalidNationalIdBeforeSavingFiles()
    {
        await using var context = CreateContext();
        var breeder = CreateUser(UserRole.Breeder);
        context.Users.Add(breeder);
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService();
        var controller = CreateController(context, storage, breeder.Id, UserRole.Breeder);
        var documents = CreateRequiredPdfFiles();

        var result = await SubmitDocuments(controller, "123", documents);

        AssertProfileRedirect(result);
        Assert.Null(breeder.KycDocument);
        Assert.Empty(storage.PrivateSaveFolders);
        Assert.Contains("ErrorMessage", controller.TempData.Keys);
    }

    [Fact]
    public async Task SubmitBreederDocumentsAsync_RejectsUnsupportedFileContentBeforeSavingAnything()
    {
        await using var context = CreateContext();
        var breeder = CreateUser(UserRole.Breeder);
        context.Users.Add(breeder);
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService();
        var controller = CreateController(context, storage, breeder.Id, UserRole.Breeder);
        var documents = CreateRequiredPdfFiles();
        documents[1] = CreateFile("front.pdf", "idCardFront", [1, 2, 3, 4, 5]);

        var result = await SubmitDocuments(controller, "12345678901234", documents);

        AssertProfileRedirect(result);
        Assert.Empty(storage.PrivateSaveFolders);
        Assert.Null(breeder.KycDocument);
        Assert.Contains("ErrorMessage", controller.TempData.Keys);
    }

    [Fact]
    public async Task SubmitBreederDocumentsAsync_RejectsSingleDocumentLargerThanFiveMegabytes()
    {
        await using var context = CreateContext();
        var breeder = CreateUser(UserRole.Breeder);
        context.Users.Add(breeder);
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService();
        var controller = CreateController(context, storage, breeder.Id, UserRole.Breeder);
        var documents = CreateRequiredPdfFiles();
        documents[0] = CreateSizedFile("iban.pdf", "ibanDocument", 5 * 1024 * 1024 + 1);

        var result = await SubmitDocuments(controller, "12345678901234", documents);

        AssertProfileRedirect(result);
        Assert.Null(breeder.KycDocument);
        Assert.Empty(storage.PrivateSaveFolders);
        Assert.Contains("ErrorMessage", controller.TempData.Keys);
    }

    [Fact]
    public async Task SubmitBreederDocumentsAsync_RejectsTotalDocumentsLargerThanTwentyMegabytes()
    {
        await using var context = CreateContext();
        var breeder = CreateUser(UserRole.Breeder);
        context.Users.Add(breeder);
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService();
        var controller = CreateController(context, storage, breeder.Id, UserRole.Breeder);
        var documents = CreateRequiredPdfFiles();
        for (var index = 0; index < documents.Length; index++)
        {
            documents[index] = CreateSizedFile(documents[index]!.FileName, documents[index]!.Name, 3 * 1024 * 1024);
        }

        var result = await SubmitDocuments(controller, "12345678901234", documents);

        AssertProfileRedirect(result);
        Assert.Null(breeder.KycDocument);
        Assert.Empty(storage.PrivateSaveFolders);
        Assert.Contains("ErrorMessage", controller.TempData.Keys);
    }

    [Fact]
    public async Task SubmitBreederDocumentsAsync_RequiresAllDocumentsBeforePersistingKyc()
    {
        await using var context = CreateContext();
        var breeder = CreateUser(UserRole.Breeder);
        context.Users.Add(breeder);
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService();
        var controller = CreateController(context, storage, breeder.Id, UserRole.Breeder);
        var documents = CreateRequiredPdfFiles();
        documents[6] = null;

        var result = await SubmitDocuments(controller, "12345678901234", documents);

        AssertProfileRedirect(result);
        Assert.Empty(storage.PrivateSaveFolders);
        Assert.Null(breeder.KycDocument);
        Assert.Contains("ErrorMessage", controller.TempData.Keys);
    }

    [Fact]
    public async Task SubmitBreederDocumentsAsync_SavesValidPrivateDocumentsAndResetsReviewState()
    {
        await using var context = CreateContext();
        var breeder = CreateUser(UserRole.Breeder);
        breeder.Status = UserStatus.Rejected;
        breeder.KycDocument = new KycDocument
        {
            UserId = breeder.Id,
            IsVerified = false,
            RejectionReason = "Old reason",
            ReviewedBy = Guid.NewGuid(),
            ReviewedAt = DateTime.UtcNow
        };
        breeder.BreederProfile = new BreederProfile
        {
            UserId = breeder.Id,
            PhysicalPapersSent = false,
            PhysicalPapersVerified = true,
            VerifiedAt = DateTime.UtcNow
        };
        context.Users.Add(breeder);
        context.KycDocuments.Add(breeder.KycDocument);
        context.BreederProfiles.Add(breeder.BreederProfile);
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService();
        var controller = CreateController(context, storage, breeder.Id, UserRole.Breeder);
        var documents = CreateRequiredPdfFiles();

        var result = await SubmitDocuments(controller, " 12345678901234 ", documents);

        AssertProfileRedirect(result);
        Assert.Equal("12345678901234", breeder.KycDocument!.NationalId);
        Assert.Equal("private-uploads/kyc/bank-iban/iban.pdf", breeder.KycDocument.IbanDocumentUrl);
        Assert.Equal("private-uploads/kyc/id-cards/front.pdf", breeder.KycDocument.IdCardFrontUrl);
        Assert.Equal("private-uploads/kyc/id-cards/back.pdf", breeder.KycDocument.IdCardBackUrl);
        Assert.Equal("private-uploads/kyc/criminal-records/criminal.pdf", breeder.BreederProfile!.CriminalRecordUrl);
        Assert.Equal("private-uploads/kyc/farm-documents/farm.pdf", breeder.KycDocument.FarmDocumentsUrl);
        Assert.Equal(breeder.KycDocument.FarmDocumentsUrl, breeder.BreederProfile.FarmDocumentsUrl);
        Assert.Equal("private-uploads/kyc/agricultural-cards/card.pdf", breeder.KycDocument.AgriculturalCardUrl);
        Assert.Equal(breeder.KycDocument.AgriculturalCardUrl, breeder.BreederProfile.AgriculturalCardUrl);
        Assert.Equal("private-uploads/kyc/contracts/contract.pdf", breeder.KycDocument.ContractUrl);
        Assert.Equal(breeder.KycDocument.ContractUrl, breeder.BreederProfile.ContractUrl);
        Assert.False(breeder.KycDocument.IsVerified);
        Assert.Null(breeder.KycDocument.RejectionReason);
        Assert.Null(breeder.KycDocument.ReviewedAt);
        Assert.Null(breeder.KycDocument.ReviewedBy);
        Assert.Equal(UserStatus.Pending, breeder.Status);
        Assert.True(breeder.BreederProfile.PhysicalPapersSent);
        Assert.False(breeder.BreederProfile.PhysicalPapersVerified);
        Assert.Null(breeder.BreederProfile.VerifiedAt);
        Assert.Equal(7, storage.PrivateSaveFolders.Count);
        Assert.Contains("SuccessMessage", controller.TempData.Keys);
    }

    [Fact]
    public async Task DocumentAsync_ForbidsUserFromReadingAnotherUsersPrivateDocument()
    {
        await using var context = CreateContext();
        var owner = CreateUser();
        owner.KycDocument = new KycDocument { UserId = owner.Id, IdCardFrontUrl = "private-uploads/kyc/front.pdf" };
        context.Users.Add(owner);
        context.KycDocuments.Add(owner.KycDocument);
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService();
        var controller = CreateController(context, storage, Guid.NewGuid(), UserRole.Investor);

        var result = await controller.Document("IdCardFront", owner.Id);

        Assert.IsType<ForbidResult>(result);
        Assert.Null(storage.RequestedPrivateFilePath);
    }

    [Fact]
    public async Task DocumentAsync_ForOwnerReturnsPrivateDocumentAndNoSniffHeader()
    {
        await using var context = CreateContext();
        var owner = CreateUser();
        owner.KycDocument = new KycDocument { UserId = owner.Id, IdCardFrontUrl = "private-uploads/kyc/front.pdf" };
        context.Users.Add(owner);
        context.KycDocuments.Add(owner.KycDocument);
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService
        {
            ExpectedPrivatePath = "private-uploads/kyc/front.pdf",
            PrivateFile = new StoredPrivateFile(new MemoryStream([1, 2, 3]), "application/pdf", "document.pdf")
        };
        var controller = CreateController(context, storage, owner.Id);

        var result = await controller.Document("IdCardFront");

        var file = Assert.IsType<FileStreamResult>(result);
        Assert.Equal("application/pdf", file.ContentType);
        Assert.Equal("nosniff", controller.Response.Headers["X-Content-Type-Options"]);
        Assert.Equal("private-uploads/kyc/front.pdf", storage.RequestedPrivateFilePath);
        await file.FileStream.DisposeAsync();
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static AccountController CreateController(
        ApplicationDbContext context,
        StubFileStorageService storage,
        Guid? userId = null,
        UserRole? role = null)
    {
        var httpContext = new DefaultHttpContext { Session = new TestSession() };
        if (userId.HasValue)
        {
            httpContext.Session.SetString("UserId", userId.Value.ToString());
        }
        if (role.HasValue)
        {
            httpContext.Session.SetString("UserRole", role.Value.ToString());
        }

        var controller = new AccountController(context, storage)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
            TempData = new TempDataDictionary(httpContext, new InMemoryTempDataProvider())
        };
        return controller;
    }

    private static User CreateUser(UserRole role = UserRole.Investor) => new()
    {
        Id = Guid.NewGuid(),
        Name = "Test User",
        Phone = "01012345678",
        PasswordHash = "hash",
        Role = role,
        Status = UserStatus.Pending
    };

    private static IFormFile?[] CreateRequiredPdfFiles() =>
    [
        CreateFile("iban.pdf", "ibanDocument"),
        CreateFile("front.pdf", "idCardFront"),
        CreateFile("back.pdf", "idCardBack"),
        CreateFile("criminal.pdf", "criminalRecord"),
        CreateFile("farm.pdf", "farmDocuments"),
        CreateFile("card.pdf", "agriculturalCard"),
        CreateFile("contract.pdf", "contractDocument")
    ];

    private static Task<IActionResult> SubmitDocuments(
        AccountController controller, string nationalId, IFormFile?[] files) =>
        controller.SubmitBreederDocuments(
            nationalId,
            files[0], files[1], files[2], files[3], files[4], files[5], files[6]);

    private static FormFile CreateFile(string fileName, string formName, byte[]? content = null)
    {
        content ??= System.Text.Encoding.ASCII.GetBytes("%PDF-test-content");
        return new FormFile(new MemoryStream(content), 0, content.Length, formName, fileName);
    }

    private static FormFile CreateSizedFile(string fileName, string formName, long length) =>
        new(new MemoryStream([0]), 0, length, formName, fileName);

    private static void AssertProfileRedirect(IActionResult result)
    {
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Profile", redirect.ActionName);
    }

    private sealed class StubFileStorageService : IFileStorageService
    {
        public string? ExpectedPrivatePath { get; init; }
        public StoredPrivateFile? PrivateFile { get; init; }
        public string? RequestedPrivateFilePath { get; private set; }
        public List<string> PublicSaveFolders { get; } = new();
        public List<string> PrivateSaveFolders { get; } = new();
        public List<string> DeletedPublicUrls { get; } = new();

        public Task<string> SaveFileAsync(Stream fileStream, string fileName, string folder)
        {
            PublicSaveFolders.Add(folder);
            return Task.FromResult($"/uploads/{folder}/{fileName}");
        }

        public Task<string> SavePrivateFileAsync(Stream fileStream, string fileName, string folder)
        {
            PrivateSaveFolders.Add(folder);
            return Task.FromResult($"private-uploads/{folder}/{fileName}");
        }

        public Task<StoredPrivateFile?> GetPrivateFileAsync(string relativePath)
        {
            RequestedPrivateFilePath = relativePath;
            return Task.FromResult(relativePath == ExpectedPrivatePath ? PrivateFile : null);
        }

        public Task<string?> CopyPublicUploadToPrivateAsync(string publicUrl, string folder) =>
            Task.FromResult<string?>(null);

        public Task<bool> DeletePublicUploadAsync(string publicUrl)
        {
            DeletedPublicUrls.Add(publicUrl);
            return Task.FromResult(true);
        }

        public Task<bool> DeleteFileAsync(string relativePath) => Task.FromResult(false);
    }

    private sealed class TestSession : ISession
    {
        private readonly Dictionary<string, byte[]> _values = new(StringComparer.Ordinal);
        public string Id { get; } = Guid.NewGuid().ToString("N");
        public bool IsAvailable => true;
        public IEnumerable<string> Keys => _values.Keys;
        public void Clear() => _values.Clear();
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Remove(string key) => _values.Remove(key);
        public void Set(string key, byte[] value) => _values[key] = value;
        public bool TryGetValue(string key, out byte[]? value) => _values.TryGetValue(key, out value);
    }

    private sealed class InMemoryTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
