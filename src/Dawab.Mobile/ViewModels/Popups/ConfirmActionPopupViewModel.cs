using CommunityToolkit.Maui;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Dawab.Mobile.ViewModels.Popups;

public partial class ConfirmActionPopupViewModel(IPopupService popupService) : ObservableObject, IQueryAttributable
{
    [ObservableProperty]
    public partial string Title { get; set; } = "تأكيد الإجراء";

    [ObservableProperty]
    public partial string Message { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ConfirmText { get; set; } = "تأكيد";

    [ObservableProperty]
    public partial string CancelText { get; set; } = "إلغاء";

    [ObservableProperty]
    public partial bool IsDestructive { get; set; }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue(nameof(Title), out var title) && title is string titleText)
        {
            Title = titleText;
        }

        if (query.TryGetValue(nameof(Message), out var message) && message is string messageText)
        {
            Message = messageText;
        }

        if (query.TryGetValue(nameof(ConfirmText), out var confirm) && confirm is string confirmText)
        {
            ConfirmText = confirmText;
        }

        if (query.TryGetValue(nameof(CancelText), out var cancel) && cancel is string cancelText)
        {
            CancelText = cancelText;
        }

        if (query.TryGetValue(nameof(IsDestructive), out var destructive) && destructive is bool isDestructive)
        {
            IsDestructive = isDestructive;
        }
    }

    [RelayCommand]
    private Task ConfirmAsync() => CloseWithResultAsync(true);

    [RelayCommand]
    private Task CancelAsync() => CloseWithResultAsync(false);

    private static Page? ResolveHostPage() => Shell.Current?.CurrentPage ?? Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault()?.Page;

    private async Task CloseWithResultAsync(bool result)
    {
        if (ResolveHostPage() is { } page)
        {
            await popupService.ClosePopupAsync(page, result);
        }
    }
}
