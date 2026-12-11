using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dawab.Mobile.Models;
using Dawab.Mobile.Services;

namespace Dawab.Mobile.ViewModels;

public partial class ProtectionViewModel : BaseViewModel
{
    private readonly IDawabShowcaseService _showcaseService;

    public ProtectionViewModel(
        IDawabShowcaseService showcaseService,
        IThemeService themeService) : base(themeService)
    {
        _showcaseService = showcaseService;
        foreach (var pillar in showcaseService.GetProtectionPillars())
        {
            Pillars.Add(pillar);
        }

        Recalculate();
    }

    public ObservableCollection<ProtectionPillarItem> Pillars { get; } = [];
    public IReadOnlyList<int> DurationOptions { get; } = new[] { 120, 150, 180 };

    [ObservableProperty]
    public partial string CapitalText { get; set; } = "50000";

    [ObservableProperty]
    public partial int SelectedDurationDays { get; set; } = 150;

    [ObservableProperty]
    public partial string EstimatedProfitFormatted { get; set; } = "0 ج.م";

    [ObservableProperty]
    public partial string EstimatedTotalFormatted { get; set; } = "0 ج.م";

    partial void OnCapitalTextChanged(string value) => Recalculate();

    partial void OnSelectedDurationDaysChanged(int value) => Recalculate();

    [RelayCommand]
    private void SelectDuration(int days) => SelectedDurationDays = days;

    private void Recalculate()
    {
        if (!decimal.TryParse(CapitalText, out var capital) || capital < 0)
        {
            capital = 0;
        }

        var (profit, total) = _showcaseService.EstimateReturn(capital, SelectedDurationDays);
        EstimatedProfitFormatted = $"{profit:N0} ج.م";
        EstimatedTotalFormatted = $"{total:N0} ج.م";
    }
}
