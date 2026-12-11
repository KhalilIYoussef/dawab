using CommunityToolkit.Maui;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dawab.Mobile.Models;

namespace Dawab.Mobile.ViewModels.Popups;

public partial class CycleDetailsPopupViewModel(IPopupService popupService) : ObservableObject, IQueryAttributable
{
    [ObservableProperty]
    public partial CyclePreviewItem? Cycle { get; set; }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue(nameof(Cycle), out var item) && item is CyclePreviewItem cycle)
        {
            Cycle = cycle;
        }
    }

    [RelayCommand]
    private async Task CloseAsync()
    {
        var page = Shell.Current?.CurrentPage ?? Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault()?.Page;
        if (page is not null)
        {
            await popupService.ClosePopupAsync(page);
        }
    }
}
