using Dawab.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dawab.Infrastructure.Data.Configuration;

public class CycleAnimalRegistrationConfiguration : IEntityTypeConfiguration<CycleAnimalRegistration>
{
    public void Configure(EntityTypeBuilder<CycleAnimalRegistration> builder)
    {
        builder.Property(registration => registration.RegistrationNumber)
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(registration => registration.AgeInMonths);

        builder.Property(registration => registration.Gender);

        builder.HasIndex(registration => registration.RegistrationNumber)
            .IsUnique();

        builder.HasOne(registration => registration.Cycle)
            .WithMany(cycle => cycle.AnimalRegistrations)
            .HasForeignKey(registration => registration.CycleId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
