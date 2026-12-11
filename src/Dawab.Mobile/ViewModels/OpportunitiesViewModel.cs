using System.Collections.ObjectModel;
using CommunityToolkit.Maui;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dawab.Mobile.Models;
using Dawab.Mobile.Services;
using Dawab.Mobile.ViewModels.Popups;

namespace Dawab.Mobile.ViewModels;

public partial class CategoryFilterItem(string name, bool isSelected = false) : ObservableObject
{
    public string Name { get; } = name;

    [ObservableProperty]
    public partial bool IsSelected { get; set; } = isSelected;
}

public partial class OpportunitiesViewModel : BaseViewModel
{
    private readonly IDawabShowcaseService _showcaseService;
    private readonly IPopupService _popupService;
    private IReadOnlyList<CyclePreviewItem> _allCycles = [];

    public OpportunitiesViewModel(
        IDawabShowcaseService showcaseService,
        IPopupService popupService,
        IThemeService themeService) : base(themeService)
    {
        _showcaseService = showcaseService;
        _popupService = popupService;
        Categories = new[]
        {
            new CategoryFilterItem("الكل", true),
            new CategoryFilterItem("عجول"),
            new CategoryFilterItem("أغنام"),
            new CategoryFilterItem("جاموس")
        };
        LoadData();
    }

    public IReadOnlyList<CategoryFilterItem> Categories { get; }

    public ObservableCollection<CyclePreviewItem> FilteredCycles { get; } = [];

    [ObservableProperty]
    public partial string SelectedCategory { get; set; } = "الكل";

    [ObservableProperty]
    public partial string SearchQuery { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsRefreshing { get; set; }

    [ObservableProperty]
    public partial bool HasNoResults { get; set; }

    partial void OnSearchQueryChanged(string value) => ApplyFilters();

    [RelayCommand]
    private void SelectCategory(CategoryFilterItem? category)
    {
        if (category is null)
        {
            return;
        }

        foreach (var item in Categories)
        {
            item.IsSelected = ReferenceEquals(item, category);
        }

        SelectedCategory = category.Name;
        ApplyFilters();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        IsRefreshing = true;
        await Task.Delay(250);
        LoadData();
        IsRefreshing = false;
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

        await _popupService.ShowPopupAsync<CycleDetailsPopupViewModel>(
            Shell.Current,
            new PopupOptions { CanBeDismissedByTappingOutsideOfPopup = true },
            parameters);
    }

    private void LoadData()
    {
        _allCycles = _showcaseService.GetShowcaseCycles();
        ApplyFilters();
    }

    private void ApplyFilters()
    {
        var query = SearchQuery.Trim();
        var matches = _allCycles.Where(cycle =>
            (SelectedCategory == "الكل" || cycle.Category == SelectedCategory) &&
            (string.IsNullOrWhiteSpace(query)
                || cycle.AnimalType.Contains(query, StringComparison.OrdinalIgnoreCase)
                || cycle.Governorate.Contains(query, StringComparison.OrdinalIgnoreCase)
                || cycle.BreederName.Contains(query, StringComparison.OrdinalIgnoreCase)));

        FilteredCycles.Clear();
        foreach (var item in matches)
        {
            FilteredCycles.Add(item);
        }

        HasNoResults = FilteredCycles.Count == 0;
    }
}
