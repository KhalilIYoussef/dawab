using Dawab.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dawab.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    DbSet<User> Users { get; }
    DbSet<Animal> Animals { get; }
    DbSet<BreederProfile> BreederProfiles { get; }
    DbSet<KycDocument> KycDocuments { get; }
    DbSet<Cycle> Cycles { get; }
    DbSet<FatteningStage> FatteningStages { get; }
    DbSet<CycleAnimalRegistration> CycleAnimalRegistrations { get; }
    DbSet<CycleVaccinePlan> CycleVaccinePlans { get; }
    DbSet<Investment> Investments { get; }
    DbSet<ContractHead> ContractHeads { get; }
    DbSet<CycleLog> CycleLogs { get; }
    DbSet<LogFeedItem> LogFeedItems { get; }
    DbSet<LogVetRecord> LogVetRecords { get; }
    DbSet<CycleLogImage> CycleLogImages { get; }
    DbSet<InsurancePolicy> InsurancePolicies { get; }
    DbSet<InsuranceClaim> InsuranceClaims { get; }
    DbSet<CycleSettlement> CycleSettlements { get; }
    DbSet<SettlementInvestorPayout> SettlementInvestorPayouts { get; }
    DbSet<AiRiskAssessment> AiRiskAssessments { get; }
    DbSet<SupportConversation> SupportConversations { get; }
    DbSet<SupportMessage> SupportMessages { get; }

    Task SaveSupportMessageAsync(SupportMessage message, bool reopenConversation, CancellationToken cancellationToken = default);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
