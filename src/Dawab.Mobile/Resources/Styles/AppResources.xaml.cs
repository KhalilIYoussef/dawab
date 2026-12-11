namespace Dawab.Mobile.Resources.Styles;

public partial class AppResources : ResourceDictionary
{
    private ResourceDictionary? _currentThemeDictionary;

    public AppResources()
    {
        InitializeComponent();

        _currentThemeDictionary = MergedDictionaries.OfType<LightTheme>().FirstOrDefault();
    }

    public void ApplyThemeDictionary(bool isDark)
    {
        if (_currentThemeDictionary is not null)
        {
            MergedDictionaries.Remove(_currentThemeDictionary);
        }

        ResourceDictionary nextTheme = isDark ? new DarkTheme() : new LightTheme();
        MergedDictionaries.Add(nextTheme);
        _currentThemeDictionary = nextTheme;
    }
}
