using Dawab.Mobile.Services;
using Dawab.Mobile.Views;
using UraniumUI.Icons.MaterialSymbols;

namespace Dawab.Mobile;

public partial class AppShell : Shell
{
    private readonly ShellItem _loginItem;
    private readonly TabBar _homeTabBar;

    public AppShell(
        LoginPage loginPage,
        HomePage homePage,
        OpportunitiesPage opportunitiesPage,
        ProtectionPage protectionPage,
        ProfilePage profilePage,
        IAuthNavigationService navigation)
    {
        InitializeComponent();

        _loginItem = new ShellItem
        {
            Route = "login",
            Items =
            {
                new ShellSection
                {
                    Route = "login-section",
                    Items =
                    {
                        new ShellContent
                        {
                            Title = "تسجيل الدخول",
                            Route = "login-content",
                            Content = loginPage
                        }
                    }
                }
            }
        };

        _homeTabBar = new TabBar
        {
            Route = "home",
            Items =
            {
                CreateTabItem("dashboard", "الرئيسية", MaterialRounded.Home, homePage),
                CreateTabItem("opportunities", "الفرص", MaterialRounded.Agriculture, opportunitiesPage),
                CreateTabItem("protection", "الحماية", MaterialRounded.Shield, protectionPage),
                CreateTabItem("profile", "حسابي", MaterialRounded.Account_circle, profilePage)
            }
        };

        Items.Add(_loginItem);
        Items.Add(_homeTabBar);
        CurrentItem = _loginItem;

        navigation.HomeRequested += (_, _) => CurrentItem = _homeTabBar;
        navigation.LoginRequested += (_, _) => CurrentItem = _loginItem;
        Routing.RegisterRoute("register", typeof(RegisterPage));
    }

    private static ShellContent CreateTabItem(string route, string title, string iconGlyph, Page page) => new()
    {
        Route = route,
        Title = title,
        Icon = new FontImageSource
        {
            FontFamily = "MaterialRounded",
            Glyph = iconGlyph,
            Size = 22
        },
        Content = page
    };
}
