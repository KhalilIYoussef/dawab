using System.Net;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dawab.Application.DTOs.Auth;
using Dawab.Mobile.Services;
using Microsoft.Extensions.Logging;

namespace Dawab.Mobile.ViewModels;

public partial class LoginViewModel(
    IAuthApiClient authApi,
    IAuthSessionStore sessionStore,
    IAuthNavigationService navigation,
    IThemeService themeService,
    ILogger<LoginViewModel> logger) : BaseViewModel(themeService)
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoginCommand))]
    public partial string Phone { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoginCommand))]
    public partial string Password { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    private bool CanLogin => !IsBusy;

    [RelayCommand]
    private Task OpenRegistrationAsync() => Shell.Current.GoToAsync("register");

    [RelayCommand(CanExecute = nameof(CanLogin))]
    private async Task LoginAsync()
    {
        ErrorMessage = null;
        if (!Regex.IsMatch(Phone.Trim(), @"^01[0125][0-9]{8}$"))
        {
            ErrorMessage = "أدخل رقم هاتف مصري صحيحًا.";
            return;
        }
        if (string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "أدخل كلمة المرور.";
            return;
        }

        IsBusy = true;
        try
        {
            var response = await authApi.LoginAsync(new LoginDto { Phone = Phone.Trim(), Password = Password });
            await sessionStore.SaveAsync(response);
            navigation.RequestHome();
        }
        catch (ApiException exception)
        {
            logger.LogWarning(exception, "Mobile sign-in API returned HTTP {StatusCode}.", exception.StatusCode);
            ErrorMessage = exception.Message;
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "Mobile sign-in could not reach the API.");
            ErrorMessage = "تعذر الاتصال بالخادم. تحقق من اتصال الإنترنت وحاول مرة أخرى.";
        }
        catch (TaskCanceledException exception)
        {
            logger.LogWarning(exception, "Mobile sign-in API request timed out.");
            ErrorMessage = "استغرق الاتصال وقتًا طويلًا. حاول مرة أخرى.";
        }
        catch (InvalidOperationException exception)
        {
            logger.LogError(exception, "Mobile sign-in configuration or secure storage is invalid.");
            ErrorMessage = exception.Message;
        }
        catch (InvalidDataException exception)
        {
            logger.LogError(exception, "Mobile sign-in API returned an invalid response.");
            ErrorMessage = exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task RestoreSessionAsync()
    {
        if (IsBusy || await sessionStore.GetAccessTokenAsync() is null)
        {
            return;
        }

        IsBusy = true;
        try
        {
            await authApi.GetCurrentUserAsync();
            navigation.RequestHome();
        }
        catch (ApiException exception) when (exception.StatusCode == HttpStatusCode.Unauthorized)
        {
            logger.LogInformation("Stored mobile access token is no longer authorized; clearing the session.");
            await sessionStore.ClearAsync();
        }
        catch (ApiException exception)
        {
            logger.LogWarning(exception, "Mobile session validation API returned HTTP {StatusCode}.", exception.StatusCode);
            ErrorMessage = exception.Message;
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "Mobile session validation could not reach the API.");
            ErrorMessage = "تعذر الاتصال بالخادم. تحقق من اتصال الإنترنت وحاول مرة أخرى.";
        }
        catch (TaskCanceledException exception)
        {
            logger.LogWarning(exception, "Mobile session validation API request timed out.");
            ErrorMessage = "استغرق الاتصال وقتًا طويلًا. حاول مرة أخرى.";
        }
        catch (InvalidOperationException exception)
        {
            logger.LogError(exception, "Mobile session validation configuration is invalid.");
            ErrorMessage = exception.Message;
        }
        catch (InvalidDataException exception)
        {
            logger.LogError(exception, "Mobile session validation API returned an invalid response.");
            ErrorMessage = exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
