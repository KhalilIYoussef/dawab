using CommunityToolkit.Maui;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dawab.Mobile.Models;
using Dawab.Mobile.Services;
using Dawab.Mobile.ViewModels.Popups;

namespace Dawab.Mobile.ViewModels;

public partial class ProfileViewModel : BaseViewModel
{
    private readonly IAuthSessionStore _sessionStore;
    private readonly IAuthNavigationService _navigation;
    private readonly IPopupService _popupService;

    public ProfileViewModel(
        IAuthSessionStore sessionStore,
        IAuthNavigationService navigation,
        IPopupService popupService,
        IThemeService themeService) : base(themeService)
    {
        _sessionStore = sessionStore;
        _navigation = navigation;
        _popupService = popupService;
        SyncThemeOption();
    }

    [ObservableProperty]
    public partial MobileUser? User { get; set; }

    public IReadOnlyList<string> ThemeOptions { get; } = new[] { "تلقائي", "فاتح", "داكن" };

    [ObservableProperty]
    public partial string SelectedThemeOption { get; set; } = "تلقائي";

    partial void OnSelectedThemeOptionChanged(string value)
    {
        var targetMode = value switch
        {
            "فاتح" => AppTheme.Light,
            "داكن" => AppTheme.Dark,
            _ => AppTheme.Unspecified
        };

        if (ThemeService.CurrentMode != targetMode)
        {
            ThemeService.SetTheme(targetMode);
        }
    }

    public async Task LoadAsync()
    {
        User = await _sessionStore.GetUserAsync();
        SyncThemeOption();
    }

    [RelayCommand]
    private async Task SignOutAsync()
    {
        if (Shell.Current is null)
        {
            return;
        }

        var parameters = new Dictionary<string, object>
        {
            [nameof(ConfirmActionPopupViewModel.Title)] = "تسجيل الخروج",
            [nameof(ConfirmActionPopupViewModel.Message)] = "هل ترغب في تسجيل الخروج من حسابك في دواب؟",
            [nameof(ConfirmActionPopupViewModel.ConfirmText)] = "خروج",
            [nameof(ConfirmActionPopupViewModel.CancelText)] = "بقاء",
            [nameof(ConfirmActionPopupViewModel.IsDestructive)] = true
        };

        var result = await _popupService.ShowPopupAsync<ConfirmActionPopupViewModel, bool>(
            Shell.Current,
            new PopupOptions { CanBeDismissedByTappingOutsideOfPopup = true },
            parameters);

        if (result.WasDismissedByTappingOutsideOfPopup || !result.Result)
        {
            return;
        }

        await _sessionStore.ClearAsync();
        _navigation.RequestLogin();
    }

    private void SyncThemeOption()
    {
        SelectedThemeOption = ThemeService.CurrentMode switch
        {
            AppTheme.Light => "فاتح",
            AppTheme.Dark => "داكن",
            _ => "تلقائي"
        };
    }
}
