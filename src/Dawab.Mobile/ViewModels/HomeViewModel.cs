using System.Collections.ObjectModel;
using CommunityToolkit.Maui;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dawab.Mobile.Models;
using Dawab.Mobile.Services;
using Dawab.Mobile.ViewModels.Popups;

namespace Dawab.Mobile.ViewModels;

public partial class HomeViewModel(
    IAuthSessionStore sessionStore,
    IDawabShowcaseService showcaseService,
    IPopupService popupService,
    IThemeService themeService) : BaseViewModel(themeService)
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GreetingTitle))]
    public partial MobileUser? User { get; set; }

    public ObservableCollection<CyclePreviewItem> FeaturedCycles { get; } = [];

    public string GreetingTitle => string.IsNullOrWhiteSpace(User?.Name)
        ? "أهلاً بك في دَوَابّ"
        : $"أهلاً بك، {User.Name}";

    public async Task LoadAsync()
    {
        User = await sessionStore.GetUserAsync();
        if (FeaturedCycles.Count == 0)
        {
            foreach (var cycle in showcaseService.GetShowcaseCycles().Take(2))
            {
                FeaturedCycles.Add(cycle);
            }
        }
    }

    [RelayCommand]
    private async Task OpenCycleDetailsAsync(CyclePreviewItem? cycle)
    {
        if (cycle is null || Shell.Current is null)
        {
            return;
        }

        var parameters = new Dictionary<string, object>
        {
            [nameof(CycleDetailsPopupViewModel.Cycle)] = cycle
        };

        await popupService.ShowPopupAsync<CycleDetailsPopupViewModel>(
            Shell.Current,
            new PopupOptions { CanBeDismissedByTappingOutsideOfPopup = true },
            parameters);
    }

    [RelayCommand]
    private Task GoToOpportunitiesAsync() => Shell.Current.GoToAsync("//home/opportunities");

    [RelayCommand]
    private Task GoToProtectionAsync() => Shell.Current.GoToAsync("//home/protection");
}
