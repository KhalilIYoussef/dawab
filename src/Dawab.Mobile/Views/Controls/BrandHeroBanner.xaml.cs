using System.Windows.Input;
using UraniumUI.Icons.MaterialSymbols;

namespace Dawab.Mobile.Views.Controls;

public partial class BrandHeroBanner : ContentView
{
    public static readonly BindableProperty TitleProperty =
        BindableProperty.Create(nameof(Title), typeof(string), typeof(BrandHeroBanner), string.Empty);

    public static readonly BindableProperty SubtitleProperty =
        BindableProperty.Create(nameof(Subtitle), typeof(string), typeof(BrandHeroBanner), string.Empty);

    public static readonly BindableProperty BadgeTextProperty =
        BindableProperty.Create(
            nameof(BadgeText),
            typeof(string),
            typeof(BrandHeroBanner),
            string.Empty,
            propertyChanged: (bindable, _, _) => ((BrandHeroBanner)bindable).OnPropertyChanged(nameof(ShowBadge)));

    public static readonly BindableProperty ShowThemeToggleProperty =
        BindableProperty.Create(nameof(ShowThemeToggle), typeof(bool), typeof(BrandHeroBanner), true);

    public static readonly BindableProperty ThemeToggleCommandProperty =
        BindableProperty.Create(nameof(ThemeToggleCommand), typeof(ICommand), typeof(BrandHeroBanner));

    public static readonly BindableProperty ThemeIconGlyphProperty =
        BindableProperty.Create(nameof(ThemeIconGlyph), typeof(string), typeof(BrandHeroBanner), MaterialRounded.Contrast);

    public BrandHeroBanner()
    {
        InitializeComponent();
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Subtitle
    {
        get => (string)GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    public string BadgeText
    {
        get => (string)GetValue(BadgeTextProperty);
        set => SetValue(BadgeTextProperty, value);
    }

    public bool ShowBadge => !string.IsNullOrWhiteSpace(BadgeText);

    public bool ShowThemeToggle
    {
        get => (bool)GetValue(ShowThemeToggleProperty);
        set => SetValue(ShowThemeToggleProperty, value);
    }

    public ICommand? ThemeToggleCommand
    {
        get => (ICommand?)GetValue(ThemeToggleCommandProperty);
        set => SetValue(ThemeToggleCommandProperty, value);
    }

    public string ThemeIconGlyph
    {
        get => (string)GetValue(ThemeIconGlyphProperty);
        set => SetValue(ThemeIconGlyphProperty, value);
    }
}
