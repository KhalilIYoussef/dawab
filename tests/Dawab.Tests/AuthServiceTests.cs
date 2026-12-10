using Dawab.Domain.Entities;
using Dawab.Domain.Enums;
using Dawab.Infrastructure.Data;
using Dawab.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace Dawab.Tests;

public class AuthServiceTests
{
    [Fact]
    public async Task GetUserKycApprovalIssuesAsync_ListsMissingBreederRequirements()
    {
        await using var context = CreateContext();
        var breeder = CreateBreeder();
        context.Users.Add(breeder);
        await context.SaveChangesAsync();

        var service = new AuthService(context);

        var issues = await service.GetUserKycApprovalIssuesAsync(breeder.Id);

        Assert.Contains("بيانات التحقق الرقمي غير مقدمة.", issues);
        Assert.Contains("ملف المربي غير موجود.", issues);
        Assert.Contains("الرقم القومي يجب أن يتكون من 14 رقمًا.", issues);
    }

    [Fact]
    public async Task VerifyUserKycAsync_DoesNotActivateBreederBeforePaperReview()
    {
        await using var context = CreateContext();
        var breeder = CreateBreederWithDocuments(physicalPapersSent: true, physicalPapersVerified: false);
        context.Users.Add(breeder);
        await context.SaveChangesAsync();

        var service = new AuthService(context);

        var approved = await service.VerifyUserKycAsync(breeder.Id, approve: true);

        Assert.False(approved);
        Assert.Equal(UserStatus.Pending, breeder.Status);
        Assert.False(breeder.KycDocument!.IsVerified);
        Assert.Contains("الأوراق الورقية لم تُراجع وتُعتمد بعد.", await service.GetUserKycApprovalIssuesAsync(breeder.Id));
    }

    [Fact]
    public async Task VerifyBreederPhysicalPapersAsync_RequiresSubmittedPaperworkAndRequiredDocuments()
    {
        await using var context = CreateContext();
        var breeder = CreateBreederWithDocuments(physicalPapersSent: false, physicalPapersVerified: false);
        context.Users.Add(breeder);
        await context.SaveChangesAsync();

        var service = new AuthService(context);

        var verified = await service.VerifyBreederPhysicalPapersAsync(breeder.Id, approve: true);

        Assert.False(verified);
        Assert.False(breeder.BreederProfile!.PhysicalPapersVerified);
    }

    [Fact]
    public async Task VerifyUserKycAsync_ActivatesBreederAfterAllDocumentsAreReviewed()
    {
        await using var context = CreateContext();
        var breeder = CreateBreederWithDocuments(physicalPapersSent: true, physicalPapersVerified: true);
        context.Users.Add(breeder);
        await context.SaveChangesAsync();

        var service = new AuthService(context);

        var approved = await service.VerifyUserKycAsync(breeder.Id, approve: true);

        Assert.True(approved);
        Assert.Equal(UserStatus.Active, breeder.Status);
        Assert.True(breeder.KycDocument!.IsVerified);
        Assert.Empty(await service.GetUserKycApprovalIssuesAsync(breeder.Id));
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static User CreateBreeder() => new()
    {
        Id = Guid.NewGuid(),
        Name = "Test breeder",
        Phone = Guid.NewGuid().ToString("N"),
        PasswordHash = "test-hash",
        Role = UserRole.Breeder,
        Status = UserStatus.Pending
    };

    private static User CreateBreederWithDocuments(bool physicalPapersSent, bool physicalPapersVerified)
    {
        var breeder = CreateBreeder();
        breeder.KycDocument = new KycDocument
        {
            UserId = breeder.Id,
            NationalId = "12345678901234",
            IbanDocumentUrl = "private-uploads/iban.pdf",
            IdCardFrontUrl = "private-uploads/id-front.jpg",
            IdCardBackUrl = "private-uploads/id-back.jpg"
        };
        breeder.BreederProfile = new BreederProfile
        {
            UserId = breeder.Id,
            FarmName = "Test farm",
            CriminalRecordUrl = "private-uploads/criminal-record.pdf",
            FarmDocumentsUrl = "private-uploads/farm-documents.pdf",
            AgriculturalCardUrl = "private-uploads/agricultural-card.pdf",
            ContractUrl = "private-uploads/farm-contract.pdf",
            PhysicalPapersSent = physicalPapersSent,
            PhysicalPapersVerified = physicalPapersVerified
        };
        return breeder;
    }
}
