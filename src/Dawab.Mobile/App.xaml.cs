using Dawab.Mobile.Services;

namespace Dawab.Mobile;

public partial class App : Microsoft.Maui.Controls.Application
{
    private readonly IServiceProvider _services;

    public App(IServiceProvider services, IThemeService themeService)
    {
        InitializeComponent();
        themeService.Initialize(DawabResources);
        _services = services;
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(_services.GetRequiredService<AppShell>());
    }
}
