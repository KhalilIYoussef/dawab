using Dawab.Mobile.Resources.Styles;

namespace Dawab.Mobile.Services;

public interface IThemeService
{
    AppTheme CurrentMode { get; }
    bool IsDarkActive { get; }
    event EventHandler? ThemeChanged;
    void Initialize(AppResources resources);
    void SetTheme(AppTheme mode);
    void ToggleTheme();
}

public sealed class ThemeService : IThemeService
{
    private const string ThemePreferenceKey = "dawab_app_theme";
    private AppResources? _resources;

    public AppTheme CurrentMode { get; private set; } = AppTheme.Unspecified;
    public bool IsDarkActive => ResolveIsDark(CurrentMode);

    public event EventHandler? ThemeChanged;

    public void Initialize(AppResources resources)
    {
        _resources = resources;
        var saved = Preferences.Default.Get(ThemePreferenceKey, nameof(AppTheme.Unspecified));
        var mode = Enum.TryParse<AppTheme>(saved, out var parsed) ? parsed : AppTheme.Unspecified;

        if (Microsoft.Maui.Controls.Application.Current is { } app)
        {
            app.RequestedThemeChanged -= OnSystemRequestedThemeChanged;
            app.RequestedThemeChanged += OnSystemRequestedThemeChanged;
        }

        ApplyMode(mode, persist: false);
    }

    public void SetTheme(AppTheme mode) => ApplyMode(mode, persist: true);

    public void ToggleTheme() => SetTheme(IsDarkActive ? AppTheme.Light : AppTheme.Dark);

    private void ApplyMode(AppTheme mode, bool persist)
    {
        CurrentMode = mode;
        if (persist)
        {
            Preferences.Default.Set(ThemePreferenceKey, mode.ToString());
        }

        if (Microsoft.Maui.Controls.Application.Current is { } app)
        {
            app.UserAppTheme = mode;
        }

        _resources?.ApplyThemeDictionary(ResolveIsDark(mode));
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnSystemRequestedThemeChanged(object? sender, AppThemeChangedEventArgs e)
    {
        if (CurrentMode == AppTheme.Unspecified)
        {
            _resources?.ApplyThemeDictionary(e.RequestedTheme == AppTheme.Dark);
            ThemeChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private static bool ResolveIsDark(AppTheme mode)
    {
        if (mode == AppTheme.Dark)
        {
            return true;
        }

        if (mode == AppTheme.Light)
        {
            return false;
        }

        return Microsoft.Maui.Controls.Application.Current?.RequestedTheme == AppTheme.Dark;
    }
}
