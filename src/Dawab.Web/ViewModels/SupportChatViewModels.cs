namespace Dawab.Web.ViewModels;

public class SupportChatViewModel
{
    public Guid? ConversationId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public bool IsClosed { get; set; }
    public bool IsAdmin { get; set; }
    public List<SupportMessageViewModel> Messages { get; set; } = new();
}

public class SupportMessageViewModel
{
    public Guid Id { get; set; }
    public string SenderName { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public DateTime SentAt { get; set; }
    public bool IsMine { get; set; }
}

public class SupportInboxItemViewModel
{
    public Guid ConversationId { get; set; }
    public Guid UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string? LastMessage { get; set; }
    public DateTime LastMessageAt { get; set; }
    public bool IsClosed { get; set; }
    public int UnreadMessagesCount { get; set; }
}
