using System.Reflection;
using CommunityToolkit.Maui;
using Dawab.Mobile.Configuration;
using Dawab.Mobile.Services;
using Dawab.Mobile.ViewModels;
using Dawab.Mobile.ViewModels.Popups;
using Dawab.Mobile.Views;
using Dawab.Mobile.Views.Popups;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using UraniumUI;

namespace Dawab.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        using (var configurationStream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("Dawab.Mobile.appsettings.json")
            ?? throw new InvalidOperationException("The mobile appsettings.json resource is missing."))
        {
            builder.Configuration.AddJsonStream(configurationStream);
        }

        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .UseUraniumUI()
            .UseUraniumUIMaterial()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                fonts.AddMaterialSymbolsFonts();
            });

        builder.Services.Configure<ApiOptions>(builder.Configuration.GetSection(ApiOptions.SectionName));

        // Core Services
        builder.Services.AddSingleton<IThemeService, ThemeService>();
        builder.Services.AddSingleton<IDawabShowcaseService, DawabShowcaseService>();
        builder.Services.AddSingleton<IAuthSessionStore, AuthSessionStore>();
        builder.Services.AddSingleton<IAuthNavigationService, AuthNavigationService>();
        builder.Services.AddTransient<AuthTokenHandler>();
        builder.Services.AddHttpClient<IAuthApiClient, AuthApiClient>()
            .AddHttpMessageHandler<AuthTokenHandler>();

        // ViewModels
        builder.Services.AddTransient<LoginViewModel>();
        builder.Services.AddTransient<RegisterViewModel>();
        builder.Services.AddTransient<HomeViewModel>();
        builder.Services.AddTransient<OpportunitiesViewModel>();
        builder.Services.AddTransient<ProtectionViewModel>();
        builder.Services.AddTransient<ProfileViewModel>();

        // Pages
        builder.Services.AddSingleton<LoginPage>();
        builder.Services.AddTransient<RegisterPage>();
        builder.Services.AddTransient<HomePage>();
        builder.Services.AddTransient<OpportunitiesPage>();
        builder.Services.AddTransient<ProtectionPage>();
        builder.Services.AddTransient<ProfilePage>();

        // CommunityToolkit Popups
        builder.Services.AddTransientPopup<ConfirmActionPopup, ConfirmActionPopupViewModel>();
        builder.Services.AddTransientPopup<CycleDetailsPopup, CycleDetailsPopupViewModel>();

        builder.Services.AddSingleton<AppShell>();
        builder.Services.AddSingleton<App>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
