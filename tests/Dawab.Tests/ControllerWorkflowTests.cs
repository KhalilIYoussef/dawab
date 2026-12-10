using System.Security.Claims;
using Dawab.Application.Common.Interfaces;
using Dawab.Application.DTOs.Auth;
using Dawab.Application.DTOs.Cycles;
using Dawab.Application.DTOs.Investments;
using Dawab.Domain.Entities;
using Dawab.Domain.Enums;
using Dawab.Infrastructure.Data;
using Dawab.Infrastructure.Services;
using Dawab.Web.Controllers;
using Dawab.Web.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dawab.Tests;

public class ControllerWorkflowTests
{
    [Fact]
    public async Task Login_WithValidCredentialsCreatesSessionAndRedirectsByRole()
    {
        await using var context = CreateContext();
        var authService = new AuthService(context);
        var investor = CreateUser(UserRole.Investor, UserStatus.Active);
        investor.PasswordHash = authService.HashPassword("StrongPass1!");
        context.Users.Add(investor);
        await context.SaveChangesAsync();
        var controller = CreateAuthController(authService);

        var result = await controller.Login(new LoginViewModel
        {
            Phone = investor.Phone,
            Password = "StrongPass1!"
        });

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Dashboard", redirect.ActionName);
        Assert.Equal("Investments", redirect.ControllerName);
        Assert.Equal(investor.Id.ToString(), controller.HttpContext.Session.GetString("UserId"));
        Assert.Equal(UserRole.Investor.ToString(), controller.HttpContext.Session.GetString("UserRole"));
    }

    [Fact]
    public async Task Login_WithInvalidPasswordReturnsLoginViewAndAddsModelError()
    {
        await using var context = CreateContext();
        var authService = new AuthService(context);
        var investor = CreateUser(UserRole.Investor, UserStatus.Active);
        investor.PasswordHash = authService.HashPassword("StrongPass1!");
        context.Users.Add(investor);
        await context.SaveChangesAsync();
        var controller = CreateAuthController(authService);

        var result = await controller.Login(new LoginViewModel
        {
            Phone = investor.Phone,
            Password = "WrongPass1!"
        });

        Assert.IsType<ViewResult>(result);
        Assert.Contains(controller.ModelState[string.Empty]!.Errors,
            error => error.ErrorMessage == "رقم الهاتف أو كلمة المرور غير صحيحة.");
        Assert.Null(controller.HttpContext.Session.GetString("UserId"));
    }

    [Fact]
    public async Task Submit_WithValidReceiptCreatesPendingInvestmentAndRedirectsToPortfolio()
    {
        await using var context = CreateContext();
        var investor = CreateUser(UserRole.Investor, UserStatus.Active);
        var breeder = CreateUser(UserRole.Breeder, UserStatus.Active);
        var cycle = CreateFundingCycle(breeder.Id);
        context.Users.AddRange(investor, breeder);
        context.Cycles.Add(cycle);
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService();
        var controller = CreateInvestmentsController(
            new InvestmentService(context), new CycleService(context), storage, context, investor.Id);
        var receipt = new FormFile(new MemoryStream([1, 2, 3]), 0, 3, "receiptFile", "receipt.jpg");

        var result = await controller.Submit(new CreateInvestmentDto
        {
            CycleId = cycle.Id,
            Amount = 1_000m,
            HasAnimalInsurance = true
        }, receipt);

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Portfolio", redirect.ActionName);
        var investment = await context.Investments.SingleAsync();
        Assert.Equal(InvestmentStatus.PendingApproval, investment.Status);
        Assert.Equal(1_000m, investment.Amount);
        Assert.Equal("/uploads/receipts/receipt.jpg", investment.TransferReceiptUrl);
        Assert.Equal("receipts", storage.LastFolder);
        Assert.Contains("SuccessMessage", controller.TempData.Keys);
    }

    [Fact]
    public async Task Submit_WithoutReceiptDoesNotCreateInvestment()
    {
        await using var context = CreateContext();
        var investor = CreateUser(UserRole.Investor, UserStatus.Active);
        context.Users.Add(investor);
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService();
        var controller = CreateInvestmentsController(
            new InvestmentService(context), new CycleService(context), storage, context, investor.Id);

        var result = await controller.Submit(new CreateInvestmentDto(), null);

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Dashboard", redirect.ActionName);
        Assert.Empty(await context.Investments.ToListAsync());
        Assert.Null(storage.LastFolder);
        Assert.Contains("ErrorMessage", controller.TempData.Keys);
    }

    [Fact]
    public async Task InvestModal_WhenPendingRequestsReserveRemainingCapacity_ReturnsUnavailablePartial()
    {
        await using var context = CreateContext();
        var investor = CreateUser(UserRole.Investor, UserStatus.Active);
        var breeder = CreateUser(UserRole.Breeder, UserStatus.Active);
        var cycle = CreateFundingCycle(breeder.Id);
        context.Users.AddRange(investor, breeder);
        context.Cycles.Add(cycle);
        context.Investments.Add(new Investment
        {
            InvestorId = investor.Id,
            CycleId = cycle.Id,
            Amount = 1_000m,
            HeadsCount = 1,
            Status = InvestmentStatus.PendingApproval
        });
        await context.SaveChangesAsync();
        var controller = CreateInvestmentsController(
            new InvestmentService(context), new CycleService(context), new StubFileStorageService(), context, investor.Id);

        var result = await controller.InvestModal(cycle.Id);

        var partial = Assert.IsType<PartialViewResult>(result);
        Assert.Equal("_InvestmentUnavailablePartial", partial.ViewName);
    }

    [Fact]
    public async Task ReviewUserDocument_ReturnsPrivateDocumentWithNoSniffHeader()
    {
        await using var context = CreateContext();
        var user = CreateUser(UserRole.Breeder, UserStatus.Active);
        user.KycDocument = new KycDocument { IdCardFrontUrl = "private-uploads/kyc/front.jpg" };
        context.Users.Add(user);
        context.KycDocuments.Add(user.KycDocument);
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService
        {
            PrivateFilePath = "private-uploads/kyc/front.jpg",
            PrivateFile = new StoredPrivateFile(new MemoryStream([1, 2, 3]), "image/jpeg", "document.jpg")
        };
        var controller = CreateAdminController(context, Guid.NewGuid(), storage);

        var result = await controller.ReviewUserDocument(user.Id, "IdCardFront");

        var file = Assert.IsType<FileStreamResult>(result);
        Assert.Equal("image/jpeg", file.ContentType);
        Assert.Equal("nosniff", controller.Response.Headers["X-Content-Type-Options"]);
        Assert.Equal("private-uploads/kyc/front.jpg", storage.RequestedPrivateFilePath);
        await file.FileStream.DisposeAsync();
    }

    [Fact]
    public async Task ReviewUserDocument_ReturnsNotFoundForUnsupportedDocumentType()
    {
        await using var context = CreateContext();
        var user = CreateUser(UserRole.Breeder, UserStatus.Active);
        user.KycDocument = new KycDocument { IdCardFrontUrl = "private-uploads/kyc/front.jpg" };
        context.Users.Add(user);
        context.KycDocuments.Add(user.KycDocument);
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService();
        var controller = CreateAdminController(context, Guid.NewGuid(), storage);

        var result = await controller.ReviewUserDocument(user.Id, "../../secret");

        Assert.IsType<NotFoundResult>(result);
        Assert.Null(storage.RequestedPrivateFilePath);
    }

    [Fact]
    public async Task SettleCycle_ValidInvoicesCompletesCycleAndPersistsPrivateInvoicePaths()
    {
        await using var context = CreateContext();
        var breeder = CreateUser(UserRole.Breeder, UserStatus.Active);
        var investor = CreateUser(UserRole.Investor, UserStatus.Active);
        var cycle = CreateFundingCycle(breeder.Id);
        cycle.Status = CycleStatus.Active;
        var investment = new Investment
        {
            InvestorId = investor.Id,
            CycleId = cycle.Id,
            Amount = 1_000m,
            HeadsCount = 1,
            Status = InvestmentStatus.Approved
        };
        context.Users.AddRange(breeder, investor);
        context.Cycles.Add(cycle);
        context.Investments.Add(investment);
        await context.SaveChangesAsync();
        var storage = new StubFileStorageService();
        var adminId = Guid.NewGuid();
        var controller = CreateAdminController(context, adminId, storage);
        var saleReceipt = CreatePdf("sale.pdf", "saleReceipt");
        var feedInvoice = CreatePdf("feed.pdf", "feedInvoice");

        var result = await controller.SettleCycle(new SettleCycleViewModel
        {
            CycleId = cycle.Id,
            FinalSalePrice = 2_000m,
            Notes = "Completed sale"
        }, saleReceipt, feedInvoice);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(CycleStatus.Completed, cycle.Status);
        var settlement = await context.CycleSettlements.SingleAsync();
        Assert.Equal(adminId, settlement.SettledBy);
        Assert.Equal(2_000m, settlement.TotalRevenue);
        Assert.Equal("private-uploads/sale-receipts/sale.pdf", settlement.SaleReceiptFileUrl);
        Assert.Equal("private-uploads/feed-invoices/feed.pdf", settlement.FeedInvoiceFileUrl);
        Assert.Equal(new[] { "sale-receipts", "feed-invoices" }, storage.SavedPrivateFolders);
        Assert.Contains("SuccessMessage", controller.TempData.Keys);
    }

    [Fact]
    public async Task SettleCycle_RejectsInvalidInvoiceSignatureBeforeSavingFiles()
    {
        await using var context = CreateContext();
        var storage = new StubFileStorageService();
        var controller = CreateAdminController(context, Guid.NewGuid(), storage);
        var saleReceipt = new FormFile(new MemoryStream([1, 2, 3, 4, 5]), 0, 5, "saleReceipt", "sale.pdf");
        var feedInvoice = CreatePdf("feed.pdf", "feedInvoice");

        var result = await controller.SettleCycle(new SettleCycleViewModel
        {
            CycleId = Guid.NewGuid(),
            FinalSalePrice = 2_000m
        }, saleReceipt, feedInvoice);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.Empty(storage.SavedPrivateFolders);
        Assert.Empty(await context.CycleSettlements.ToListAsync());
        Assert.Contains("ErrorMessage", controller.TempData.Keys);
    }

    [Fact]
    public async Task AdminCannotApproveCycleWithoutContractDocuments()
    {
        await using var context = CreateContext();
        var breeder = CreateUser(UserRole.Breeder, UserStatus.Active);
        var cycle = CreateCycle(breeder.Id);
        context.Users.Add(breeder);
        context.Cycles.Add(cycle);
        await context.SaveChangesAsync();
        var controller = CreateAdminController(context, Guid.NewGuid());

        var result = await controller.ApproveCycle(cycle.Id, "cycles");

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Dashboard", redirect.ActionName);
        Assert.Equal(CycleStatus.Pending, cycle.Status);
        Assert.Contains("ErrorMessage", controller.TempData.Keys);
    }

    [Fact]
    public async Task AdminRejectCycleRequiresReasonAndPersistsTrimmedReason()
    {
        await using var context = CreateContext();
        var breeder = CreateUser(UserRole.Breeder, UserStatus.Active);
        var cycle = CreateCycle(breeder.Id);
        context.Users.Add(breeder);
        context.Cycles.Add(cycle);
        await context.SaveChangesAsync();
        var controller = CreateAdminController(context, Guid.NewGuid());

        var invalidResult = await controller.RejectCycle(cycle.Id, "  ", "cycles");

        Assert.IsType<RedirectToActionResult>(invalidResult);
        Assert.Equal(CycleStatus.Pending, cycle.Status);
        Assert.Contains("ErrorMessage", controller.TempData.Keys);

        var result = await controller.RejectCycle(cycle.Id, "  Missing documents  ", "cycles");

        Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(CycleStatus.Rejected, cycle.Status);
        Assert.Equal("Missing documents", cycle.AdminNote);
        Assert.Contains("SuccessMessage", controller.TempData.Keys);
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static AuthController CreateAuthController(IAuthService authService)
    {
        var controller = new AuthController(authService,
            new AuthenticationSchemeProvider(Options.Create(new AuthenticationOptions())));
        ConfigureController(controller);
        return controller;
    }

    private static InvestmentsController CreateInvestmentsController(
        IInvestmentService investments,
        ICycleService cycles,
        IFileStorageService storage,
        IApplicationDbContext context,
        Guid userId)
    {
        var controller = new InvestmentsController(investments, cycles, storage, context);
        ConfigureController(controller, userId, UserRole.Investor);
        return controller;
    }

    private static AdminController CreateAdminController(
        ApplicationDbContext context, Guid adminId, StubFileStorageService? storage = null)
    {
        var cycleService = new CycleService(context);
        var controller = new AdminController(
            new AdminService(context, cycleService, new InvestmentService(context), new InsuranceService(context),
                new SettlementService(context), new AuthService(context)),
            cycleService,
            new InvestmentService(context),
            storage ?? new StubFileStorageService());
        ConfigureController(controller, adminId, UserRole.Admin);
        return controller;
    }

    private static void ConfigureController(Controller controller, Guid? userId = null, UserRole? role = null)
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

        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        controller.TempData = new TempDataDictionary(httpContext, new InMemoryTempDataProvider());
    }

    private static User CreateUser(UserRole role, UserStatus status) => new()
    {
        Id = Guid.NewGuid(),
        Name = $"Test {role}",
        Phone = Guid.NewGuid().ToString("N"),
        PasswordHash = "test-hash",
        Role = role,
        Status = status
    };

    private static Cycle CreateCycle(Guid breederId) => new()
    {
        Id = Guid.NewGuid(),
        BreederId = breederId,
        AnimalType = "Test cattle",
        ContractNumber = $"TEST-{Guid.NewGuid():N}",
        TotalHeads = 1,
        AvailableHeads = 1,
        StartPricePerHead = 1_000m,
        FundingGoal = 1_000m,
        Status = CycleStatus.Pending
    };

    private static Cycle CreateFundingCycle(Guid breederId)
    {
        var cycle = CreateCycle(breederId);
        cycle.Status = CycleStatus.Funding;
        return cycle;
    }

    private static FormFile CreatePdf(string fileName, string formName)
    {
        var bytes = System.Text.Encoding.ASCII.GetBytes("%PDF-test");
        return new FormFile(new MemoryStream(bytes), 0, bytes.Length, formName, fileName);
    }

    private sealed class StubFileStorageService : IFileStorageService
    {
        public string? LastFolder { get; private set; }
        public string? PrivateFilePath { get; init; }
        public StoredPrivateFile? PrivateFile { get; init; }
        public string? RequestedPrivateFilePath { get; private set; }
        public List<string> SavedPrivateFolders { get; } = new();

        public Task<string> SaveFileAsync(Stream fileStream, string fileName, string folder)
        {
            LastFolder = folder;
            return Task.FromResult($"/uploads/{folder}/{fileName}");
        }

        public Task<string> SavePrivateFileAsync(Stream fileStream, string fileName, string folder)
        {
            SavedPrivateFolders.Add(folder);
            return Task.FromResult($"private-uploads/{folder}/{fileName}");
        }

        public Task<StoredPrivateFile?> GetPrivateFileAsync(string relativePath)
        {
            RequestedPrivateFilePath = relativePath;
            return Task.FromResult(relativePath == PrivateFilePath ? PrivateFile : null);
        }

        public Task<string?> CopyPublicUploadToPrivateAsync(string publicUrl, string folder) =>
            Task.FromResult<string?>(null);

        public Task<bool> DeletePublicUploadAsync(string publicUrl) => Task.FromResult(false);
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
