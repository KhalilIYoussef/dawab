using Dawab.Application.Common.Interfaces;
using Dawab.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dawab.Infrastructure.Data;

public class ApplicationDbContext : DbContext, IApplicationDbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Animal> Animals => Set<Animal>();
    public DbSet<BreederProfile> BreederProfiles => Set<BreederProfile>();
    public DbSet<KycDocument> KycDocuments => Set<KycDocument>();
    public DbSet<Cycle> Cycles => Set<Cycle>();
    public DbSet<FatteningStage> FatteningStages => Set<FatteningStage>();
    public DbSet<CycleContractDocument> CycleContractDocuments => Set<CycleContractDocument>();
    public DbSet<CycleAnimalRegistration> CycleAnimalRegistrations => Set<CycleAnimalRegistration>();
    public DbSet<CycleVaccinePlan> CycleVaccinePlans => Set<CycleVaccinePlan>();
    public DbSet<Investment> Investments => Set<Investment>();
    public DbSet<ContractHead> ContractHeads => Set<ContractHead>();
    public DbSet<CycleLog> CycleLogs => Set<CycleLog>();
    public DbSet<LogFeedItem> LogFeedItems => Set<LogFeedItem>();
    public DbSet<LogVetRecord> LogVetRecords => Set<LogVetRecord>();
    public DbSet<CycleLogImage> CycleLogImages => Set<CycleLogImage>();
    public DbSet<InsurancePolicy> InsurancePolicies => Set<InsurancePolicy>();
    public DbSet<InsuranceClaim> InsuranceClaims => Set<InsuranceClaim>();
    public DbSet<CycleSettlement> CycleSettlements => Set<CycleSettlement>();
    public DbSet<SettlementInvestorPayout> SettlementInvestorPayouts => Set<SettlementInvestorPayout>();
    public DbSet<AiRiskAssessment> AiRiskAssessments => Set<AiRiskAssessment>();
    public DbSet<SupportConversation> SupportConversations => Set<SupportConversation>();
    public DbSet<SupportMessage> SupportMessages => Set<SupportMessage>();

    public async Task SaveSupportMessageAsync(
        SupportMessage message,
        bool reopenConversation,
        CancellationToken cancellationToken = default)
    {
        if (!Database.IsRelational())
        {
            var conversation = await SupportConversations.SingleOrDefaultAsync(
                item => item.Id == message.ConversationId,
                cancellationToken);
            if (conversation == null)
            {
                throw new InvalidOperationException("The support conversation no longer exists.");
            }

            conversation.LastMessageAt = message.CreatedAt;
            if (reopenConversation)
            {
                conversation.IsClosed = false;
            }

            SupportMessages.Add(message);
            await SaveChangesAsync(cancellationToken);
            return;
        }

        var strategy = Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
            if (reopenConversation)
            {
                await Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE [SupportConversations] SET [LastMessageAt] = {message.CreatedAt}, [IsClosed] = 0 WHERE [Id] = {message.ConversationId}",
                    cancellationToken);
            }
            else
            {
                await Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE [SupportConversations] SET [LastMessageAt] = {message.CreatedAt} WHERE [Id] = {message.ConversationId}",
                    cancellationToken);
            }

            await Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO [SupportMessages] ([Id], [ConversationId], [SenderUserId], [Body], [IsRead], [CreatedAt], [UpdatedAt]) VALUES ({message.Id}, {message.ConversationId}, {message.SenderUserId}, {message.Body}, {message.IsRead}, {message.CreatedAt}, {message.UpdatedAt})",
                cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
