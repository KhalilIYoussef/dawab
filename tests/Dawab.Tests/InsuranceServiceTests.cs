using Dawab.Application.DTOs.Insurance;
using Dawab.Domain.Entities;
using Dawab.Domain.Enums;
using Dawab.Infrastructure.Data;
using Dawab.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace Dawab.Tests;

public class InsuranceServiceTests
{
    [Fact]
    public async Task GetFundSummaryAsync_SubtractsApprovedClaimsAndCountsPoliciesByType()
    {
        await using var context = CreateContext();
        context.InsurancePolicies.AddRange(
            CreatePolicy(PolicyType.AnimalLifeInsurance, 300m),
            CreatePolicy(PolicyType.AnimalLifeInsurance, 200m),
            CreatePolicy(PolicyType.BarnInsurance, 500m));
        context.InsuranceClaims.AddRange(
            new InsuranceClaim { PolicyId = Guid.NewGuid(), ClaimantId = Guid.NewGuid(), ClaimAmount = 400m, ApprovedAmount = 250m, Status = ClaimStatus.Approved },
            new InsuranceClaim { PolicyId = Guid.NewGuid(), ClaimantId = Guid.NewGuid(), ClaimAmount = 100m, Status = ClaimStatus.Pending },
            new InsuranceClaim { PolicyId = Guid.NewGuid(), ClaimantId = Guid.NewGuid(), ClaimAmount = 50m, Status = ClaimStatus.Rejected });
        await context.SaveChangesAsync();

        var service = new InsuranceService(context);

        var summary = await service.GetFundSummaryAsync();

        Assert.Equal(750m, summary.TotalFundBalance);
        Assert.Equal(500m, summary.TotalAnimalLifeInsuranceCollected);
        Assert.Equal(2, summary.AnimalPoliciesCount);
        Assert.Equal(500m, summary.TotalBarnInsuranceCollected);
        Assert.Equal(1, summary.BarnPoliciesCount);
        Assert.Equal(250m, summary.TotalClaimsPaid);
        Assert.Equal(1, summary.ActiveClaimsCount);
    }

    [Fact]
    public async Task FileClaimAsync_CreatesPendingClaimLinkedToPolicy()
    {
        await using var context = CreateContext();
        var policy = CreatePolicy(PolicyType.AnimalLifeInsurance, 300m);
        context.InsurancePolicies.Add(policy);
        await context.SaveChangesAsync();
        var claimantId = Guid.NewGuid();
        var service = new InsuranceService(context);
        var incidentDate = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

        var result = await service.FileClaimAsync(claimantId, new CreateClaimDto
        {
            PolicyId = policy.Id,
            IncidentDate = incidentDate,
            IncidentType = "مرض",
            Description = "تقرير طبي مرفق",
            ClaimAmount = 250m,
            VetInspectionReportUrl = "private-uploads/vet-report.pdf"
        });

        var savedClaim = await context.InsuranceClaims.SingleAsync();
        Assert.Equal(policy.Id, savedClaim.PolicyId);
        Assert.Equal(claimantId, savedClaim.ClaimantId);
        Assert.Equal(ClaimStatus.Pending, savedClaim.Status);
        Assert.Equal(250m, result.ClaimAmount);
        Assert.Equal(policy.PolicyNumber, result.PolicyNumber);
        Assert.Equal("private-uploads/vet-report.pdf", savedClaim.VetInspectionReportUrl);
    }

    [Fact]
    public async Task FileClaimAsync_WhenPolicyDoesNotExist_ThrowsAndDoesNotPersistClaim()
    {
        await using var context = CreateContext();
        var service = new InsuranceService(context);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.FileClaimAsync(
            Guid.NewGuid(),
            new CreateClaimDto { PolicyId = Guid.NewGuid(), ClaimAmount = 100m }));

        Assert.Equal("وثيقة التأمين غير موجودة.", exception.Message);
        Assert.Empty(await context.InsuranceClaims.ToListAsync());
    }

    [Fact]
    public async Task ReviewClaimAsync_ApprovalRecordsAmountAndResolution()
    {
        await using var context = CreateContext();
        var claim = CreateClaim(ClaimStatus.Pending, 300m);
        context.InsuranceClaims.Add(claim);
        await context.SaveChangesAsync();
        var adminId = Guid.NewGuid();
        var service = new InsuranceService(context);

        var reviewed = await service.ReviewClaimAsync(claim.Id, adminId, approve: true, approvedAmount: 275m, notes: "تمت مراجعة المستندات");

        Assert.True(reviewed);
        Assert.Equal(ClaimStatus.Approved, claim.Status);
        Assert.Equal(275m, claim.ApprovedAmount);
        Assert.Equal(adminId, claim.ResolvedBy);
        Assert.Equal("تمت مراجعة المستندات", claim.ResolutionNotes);
        Assert.NotNull(claim.ResolvedAt);
    }

    [Fact]
    public async Task ReviewClaimAsync_RejectionDoesNotDeductFromInsuranceFund()
    {
        await using var context = CreateContext();
        var policy = CreatePolicy(PolicyType.AnimalLifeInsurance, 300m);
        var claim = CreateClaim(ClaimStatus.Pending, 200m);
        claim.PolicyId = policy.Id;
        context.InsurancePolicies.Add(policy);
        context.InsuranceClaims.Add(claim);
        await context.SaveChangesAsync();
        var service = new InsuranceService(context);

        var reviewed = await service.ReviewClaimAsync(claim.Id, Guid.NewGuid(), approve: false, approvedAmount: 200m, notes: "المستندات غير مكتملة");
        var summary = await service.GetFundSummaryAsync();

        Assert.True(reviewed);
        Assert.Equal(ClaimStatus.Rejected, claim.Status);
        Assert.Equal(0m, claim.ApprovedAmount);
        Assert.Equal(300m, summary.TotalFundBalance);
        Assert.Equal("المستندات غير مكتملة", claim.ResolutionNotes);
    }

    [Fact]
    public async Task ReviewClaimAsync_WhenClaimDoesNotExist_ReturnsFalse()
    {
        await using var context = CreateContext();
        var service = new InsuranceService(context);

        var reviewed = await service.ReviewClaimAsync(Guid.NewGuid(), Guid.NewGuid(), approve: true, approvedAmount: 100m, notes: null);

        Assert.False(reviewed);
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static InsurancePolicy CreatePolicy(PolicyType type, decimal premium) => new()
    {
        Id = Guid.NewGuid(),
        PolicyNumber = $"POL-{Guid.NewGuid():N}",
        PolicyType = type,
        CycleId = Guid.NewGuid(),
        PremiumAmount = premium
    };

    private static InsuranceClaim CreateClaim(ClaimStatus status, decimal amount) => new()
    {
        Id = Guid.NewGuid(),
        PolicyId = Guid.NewGuid(),
        ClaimantId = Guid.NewGuid(),
        IncidentDate = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
        IncidentType = "مرض",
        Description = "تفاصيل الواقعة",
        ClaimAmount = amount,
        Status = status
    };
}
