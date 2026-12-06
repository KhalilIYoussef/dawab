using Dawab.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dawab.Infrastructure.Data.Configurations;

public class SupportConversationConfiguration : IEntityTypeConfiguration<SupportConversation>
{
    public void Configure(EntityTypeBuilder<SupportConversation> builder)
    {
        builder.HasIndex(conversation => conversation.UserId).IsUnique();
        builder.HasIndex(conversation => conversation.LastMessageAt);
        builder.HasOne(conversation => conversation.User)
            .WithMany(user => user.SupportConversations)
            .HasForeignKey(conversation => conversation.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
