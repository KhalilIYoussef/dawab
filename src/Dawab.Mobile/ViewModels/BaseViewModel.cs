using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dawab.Mobile.Services;
using UraniumUI.Icons.MaterialSymbols;

namespace Dawab.Mobile.ViewModels;

public abstract partial class BaseViewModel : ObservableObject
{
    protected IThemeService ThemeService { get; }

    protected BaseViewModel(IThemeService themeService)
    {
        ThemeService = themeService;
        ThemeService.ThemeChanged += (_, _) => OnPropertyChanged(nameof(ThemeIconGlyph));
    }

    public string ThemeIconGlyph => ThemeService.IsDarkActive
        ? MaterialRounded.Light_mode
        : MaterialRounded.Dark_mode;

    [RelayCommand]
    protected void ToggleTheme() => ThemeService.ToggleTheme();
}
