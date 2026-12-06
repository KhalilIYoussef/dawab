namespace Dawab.Domain.Entities;

public class SupportMessage : BaseEntity
{
    public Guid ConversationId { get; set; }
    public SupportConversation Conversation { get; set; } = null!;
    public Guid SenderUserId { get; set; }
    public User Sender { get; set; } = null!;
    public string Body { get; set; } = string.Empty;
    public bool IsRead { get; set; }
}
