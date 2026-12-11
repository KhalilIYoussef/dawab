using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dawab.Application.DTOs.Auth;
using Dawab.Domain.Enums;
using Dawab.Mobile.Services;
using Microsoft.Extensions.Logging;

namespace Dawab.Mobile.ViewModels;

public partial class RegisterViewModel(
    IAuthApiClient authApi,
    IAuthSessionStore sessionStore,
    IAuthNavigationService navigation,
    IThemeService themeService,
    ILogger<RegisterViewModel> logger) : BaseViewModel(themeService)
{
    public IReadOnlyList<string> Roles { get; } = new[] { "مستثمر", "مربي" };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBreeder))]
    public partial string SelectedRole { get; set; } = "مستثمر";

    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Phone { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Email { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Password { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ConfirmPassword { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string FarmName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Governorate { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RegisterCommand))]
    public partial bool IsBusy { get; set; }

    public bool IsBreeder => SelectedRole == "مربي";

    private bool CanRegister => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanRegister))]
    private async Task RegisterAsync()
    {
        ErrorMessage = null;
        if (Name.Trim().Length is < 3 or > 100)
        {
            ErrorMessage = "يجب أن يكون الاسم من 3 إلى 100 حرف.";
            return;
        }
        if (!Regex.IsMatch(Phone.Trim(), @"^01[0125][0-9]{8}$"))
        {
            ErrorMessage = "أدخل رقم هاتف مصري صحيحًا.";
            return;
        }
        if (Password != ConfirmPassword)
        {
            ErrorMessage = "كلمتا المرور غير متطابقتين.";
            return;
        }

        IsBusy = true;
        try
        {
            var response = await authApi.RegisterAsync(new RegisterDto
            {
                Name = Name.Trim(),
                Phone = Phone.Trim(),
                Email = string.IsNullOrWhiteSpace(Email) ? null : Email.Trim(),
                Password = Password,
                Role = IsBreeder ? UserRole.Breeder : UserRole.Investor,
                FarmName = string.IsNullOrWhiteSpace(FarmName) ? null : FarmName.Trim(),
                Governorate = string.IsNullOrWhiteSpace(Governorate) ? null : Governorate.Trim()
            });
            await sessionStore.SaveAsync(response);
            navigation.RequestHome();
        }
        catch (ApiException exception)
        {
            logger.LogWarning(exception, "Mobile registration API returned HTTP {StatusCode}.", exception.StatusCode);
            ErrorMessage = exception.Message;
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "Mobile registration could not reach the API.");
            ErrorMessage = "تعذر الاتصال بالخادم. تحقق من اتصال الإنترنت وحاول مرة أخرى.";
        }
        catch (TaskCanceledException exception)
        {
            logger.LogWarning(exception, "Mobile registration API request timed out.");
            ErrorMessage = "استغرق الاتصال وقتًا طويلًا. حاول مرة أخرى.";
        }
        catch (InvalidOperationException exception)
        {
            logger.LogError(exception, "Mobile registration configuration or secure storage is invalid.");
            ErrorMessage = exception.Message;
        }
        catch (InvalidDataException exception)
        {
            logger.LogError(exception, "Mobile registration API returned an invalid response.");
            ErrorMessage = exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void ReturnToLogin() => navigation.RequestLogin();
}
