using Dawab.Application.Common.Interfaces;
using Dawab.Domain.Entities;
using Dawab.Domain.Enums;
using Dawab.Web.Filters;
using Dawab.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Dawab.Web.Controllers;

[RequireRole(UserRole.Admin, UserRole.Breeder, UserRole.Investor)]
public class SupportController : Controller
{
    private readonly IApplicationDbContext _context;

    public SupportController(IApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> Chat()
    {
        if (!TryGetCurrentUser(out var userId, out var role))
        {
            return RedirectToAction("Login", "Auth");
        }
        if (role == UserRole.Admin)
        {
            return RedirectToAction(nameof(Inbox));
        }

        var user = await _context.Users.SingleOrDefaultAsync(account => account.Id == userId);
        if (user == null)
        {
            return NotFound();
        }

        var conversation = await _context.SupportConversations
            .Include(item => item.Messages)
            .ThenInclude(message => message.Sender)
            .SingleOrDefaultAsync(item => item.UserId == userId);

        if (conversation != null)
        {
            var unreadMessages = conversation.Messages.Where(message => message.SenderUserId != userId && !message.IsRead).ToList();
            foreach (var message in unreadMessages)
            {
                message.IsRead = true;
            }
            if (unreadMessages.Count > 0)
            {
                await _context.SaveChangesAsync();
            }
        }

        return View("Chat", BuildChatViewModel(conversation, user.Name, userId, false));
    }

    [HttpGet]
    public async Task<IActionResult> Inbox()
    {
        if (!IsCurrentUserAdmin())
        {
            return Forbid();
        }

        var conversations = await _context.SupportConversations
            .Include(conversation => conversation.User)
            .Include(conversation => conversation.Messages)
            .OrderByDescending(conversation => conversation.LastMessageAt ?? conversation.CreatedAt)
            .Take(100)
            .ToListAsync();

        var model = conversations.Select(conversation =>
        {
            var latestMessage = conversation.Messages.OrderByDescending(message => message.CreatedAt).FirstOrDefault();
            return new SupportInboxItemViewModel
            {
                ConversationId = conversation.Id,
                UserId = conversation.UserId,
                UserName = conversation.User.Name,
                Phone = conversation.User.Phone,
                LastMessage = latestMessage?.Body,
                LastMessageAt = conversation.LastMessageAt ?? conversation.CreatedAt,
                IsClosed = conversation.IsClosed,
                UnreadMessagesCount = conversation.Messages.Count(message => message.SenderUserId == conversation.UserId && !message.IsRead)
            };
        }).ToList();

        ViewBag.UnreadCount = model.Sum(conversation => conversation.UnreadMessagesCount);
        return View("Inbox", model);
    }

    [HttpGet]
    public async Task<IActionResult> Conversation(Guid id)
    {
        if (!IsCurrentUserAdmin())
        {
            return Forbid();
        }

        var conversation = await _context.SupportConversations
            .Include(item => item.User)
            .Include(item => item.Messages)
            .ThenInclude(message => message.Sender)
            .SingleOrDefaultAsync(item => item.Id == id);
        if (conversation == null)
        {
            return NotFound();
        }

        foreach (var message in conversation.Messages.Where(message => message.SenderUserId == conversation.UserId && !message.IsRead))
        {
            message.IsRead = true;
        }
        await _context.SaveChangesAsync();

        return View("Chat", BuildChatViewModel(conversation, conversation.User.Name, GetCurrentUserId(), true));
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Updates(Guid? conversationId)
    {
        if (!TryGetCurrentUser(out var currentUserId, out var role))
        {
            return Unauthorized();
        }

        IQueryable<SupportConversation> query = _context.SupportConversations.Include(item => item.Messages).ThenInclude(message => message.Sender);
        if (role == UserRole.Admin)
        {
            if (!conversationId.HasValue)
            {
                return BadRequest();
            }
            query = query.Where(item => item.Id == conversationId.Value);
        }
        else
        {
            query = query.Where(item => item.UserId == currentUserId);
        }

        var conversation = await query.SingleOrDefaultAsync();
        if (conversation == null)
        {
            return role == UserRole.Admin ? NotFound() : Json(new { messages = Array.Empty<object>() });
        }

        var unreadMessages = conversation.Messages
            .Where(message => message.SenderUserId != currentUserId && !message.IsRead)
            .ToList();
        foreach (var message in unreadMessages)
        {
            message.IsRead = true;
        }
        if (unreadMessages.Count > 0)
        {
            await _context.SaveChangesAsync();
        }

        var messages = conversation.Messages
            .OrderBy(message => message.CreatedAt)
            .Select(message => new
            {
                message.Id,
                message.Body,
                message.CreatedAt,
                SenderName = message.Sender.Name,
                IsMine = message.SenderUserId == currentUserId
            });
        return Json(new { messages });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Send(Guid? conversationId, string? body)
    {
        if (!TryGetCurrentUser(out var senderId, out var role))
        {
            return RedirectToAction("Login", "Auth");
        }
        body = body?.Trim();
        if (string.IsNullOrWhiteSpace(body) || body.Length > 2000)
        {
            TempData["ErrorMessage"] = "اكتب رسالة لا تتجاوز 2000 حرف.";
            return role == UserRole.Admin && conversationId.HasValue
                ? RedirectToAction(nameof(Conversation), new { id = conversationId.Value })
                : RedirectToAction(nameof(Chat));
        }

        var sentAt = DateTime.UtcNow;
        SupportConversation? conversation;
        if (role == UserRole.Admin)
        {
            if (!conversationId.HasValue)
            {
                return BadRequest();
            }
            conversation = await _context.SupportConversations.SingleOrDefaultAsync(item => item.Id == conversationId.Value);
        }
        else
        {
            conversation = await _context.SupportConversations.SingleOrDefaultAsync(item => item.UserId == senderId);
            if (conversation == null)
            {
                conversation = new SupportConversation { UserId = senderId, LastMessageAt = sentAt };
                _context.SupportConversations.Add(conversation);
                await _context.SaveChangesAsync();
            }
        }

        if (conversation == null)
        {
            return NotFound();
        }

        await _context.SaveSupportMessageAsync(new SupportMessage
        {
            ConversationId = conversation.Id,
            SenderUserId = senderId,
            Body = body,
            IsRead = false,
            CreatedAt = sentAt,
            UpdatedAt = sentAt
        }, reopenConversation: role != UserRole.Admin);

        return role == UserRole.Admin
            ? RedirectToAction(nameof(Conversation), new { id = conversation.Id })
            : RedirectToAction(nameof(Chat));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetClosed(Guid id, bool isClosed, bool returnToInbox = false)
    {
        if (!IsCurrentUserAdmin())
        {
            return Forbid();
        }

        var conversation = await _context.SupportConversations.SingleOrDefaultAsync(item => item.Id == id);
        if (conversation == null)
        {
            return NotFound();
        }

        conversation.IsClosed = isClosed;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = isClosed ? "تم إغلاق المحادثة." : "تمت إعادة فتح المحادثة.";
        return returnToInbox
            ? RedirectToAction(nameof(Inbox))
            : RedirectToAction(nameof(Conversation), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id)
    {
        if (!IsCurrentUserAdmin())
        {
            return Forbid();
        }

        var conversation = await _context.SupportConversations
            .SingleOrDefaultAsync(item => item.Id == id);
        if (conversation == null)
        {
            return NotFound();
        }

        _context.SupportConversations.Remove(conversation);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "تم حذف تذكرة الدعم ورسائلها.";
        return RedirectToAction(nameof(Inbox));
    }

    private static SupportChatViewModel BuildChatViewModel(
        SupportConversation? conversation,
        string userName,
        Guid currentUserId,
        bool isAdmin)
    {
        return new SupportChatViewModel
        {
            ConversationId = conversation?.Id,
            UserName = userName,
            IsClosed = conversation?.IsClosed == true,
            IsAdmin = isAdmin,
            Messages = conversation?.Messages
                .OrderBy(message => message.CreatedAt)
                .Select(message => new SupportMessageViewModel
                {
                    Id = message.Id,
                    SenderName = message.Sender.Name,
                    Body = message.Body,
                    SentAt = message.CreatedAt,
                    IsMine = message.SenderUserId == currentUserId
                }).ToList() ?? new List<SupportMessageViewModel>()
        };
    }

    private bool TryGetCurrentUser(out Guid userId, out UserRole role)
    {
        role = UserRole.Investor;
        return Guid.TryParse(HttpContext.Session.GetString("UserId"), out userId)
            && Enum.TryParse(HttpContext.Session.GetString("UserRole"), out role)
            && Enum.IsDefined(role);
    }

    private Guid GetCurrentUserId() => Guid.Parse(HttpContext.Session.GetString("UserId")!);

    private bool IsCurrentUserAdmin() => HttpContext.Session.GetString("UserRole") == UserRole.Admin.ToString();
}
