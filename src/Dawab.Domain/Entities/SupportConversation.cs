namespace Dawab.Domain.Entities;

public class SupportConversation : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public bool IsClosed { get; set; }
    public DateTime? LastMessageAt { get; set; }
    public ICollection<SupportMessage> Messages { get; set; } = new List<SupportMessage>();
}
