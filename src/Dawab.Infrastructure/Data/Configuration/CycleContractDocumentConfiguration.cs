using Dawab.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dawab.Infrastructure.Data.Configuration;

public class CycleContractDocumentConfiguration : IEntityTypeConfiguration<CycleContractDocument>
{
    public void Configure(EntityTypeBuilder<CycleContractDocument> builder)
    {
        builder.Property(document => document.FileUrl)
            .HasMaxLength(500)
            .IsRequired();

        builder.HasIndex(document => new { document.CycleId, document.PageNumber })
            .IsUnique();

        builder.HasOne(document => document.Cycle)
            .WithMany(cycle => cycle.ContractDocuments)
            .HasForeignKey(document => document.CycleId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
