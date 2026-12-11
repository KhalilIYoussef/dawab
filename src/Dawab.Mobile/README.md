# Dawab Mobile

The .NET MAUI app lives in the existing `Dawab.slnx` solution and references only the shared Application contracts and Domain types. It uses MVVM, dependency injection, typed `HttpClient` access to the existing Web host, and platform `SecureStorage` for access tokens.

## Configure the API

Set `Authentication:Jwt:SigningKey` on the Web host using a secret manager or the `Authentication__Jwt__SigningKey` environment variable. Use a randomly generated secret with at least 32 UTF-8 bytes; do not commit it. The issuer and audience default to `Dawab.Api` and `Dawab.Mobile`, and can be overridden with `Authentication__Jwt__Issuer` and `Authentication__Jwt__Audience`.

Set `Api:BaseUrl` in `Resources/Raw/appsettings.json` to the Web host's HTTPS origin, including a trailing slash, for example `https://api.example.com/`. The mobile client rejects non-HTTPS API URLs so bearer tokens are not sent over cleartext HTTP.

The API authentication endpoints are:

- `POST /api/v1/auth/login`
- `POST /api/v1/auth/register`
- `GET /api/v1/auth/me` (Bearer token required)

## Build

```powershell
dotnet build src\Dawab.Mobile\Dawab.Mobile.csproj --framework net11.0-android
dotnet build src\Dawab.Mobile\Dawab.Mobile.csproj --framework net11.0-ios
```

Building or signing the iOS app from Windows requires a configured Mac build host.

## UI design system

The app uses the free UraniumUI Material controls, CommunityToolkit.Maui utilities, CommunityToolkit.Mvvm, and Material Symbols. Shared XAML resources live in `Resources/Styles`: `AppColors.xaml`, `AppStyles.xaml`, `Typography.xaml`, `LightTheme.xaml`, `DarkTheme.xaml`, and `AppResources.xaml`. The app follows the device theme by default; users can switch themes from the hero banner or profile settings. Shell tabs use Material Symbols and are shown only on signed-in screens.

The login, registration, dashboard, opportunities, protection, and profile screens use reusable cards, Material fields, shared typography, and lightweight entrance/touch animations. Opportunity and protection preview content is currently local showcase data; it must not be presented as live investment availability until connected to verified backend endpoints.
