using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Dawab.Application.DTOs.Auth;
using Dawab.Mobile.Configuration;
using Dawab.Mobile.Models;
using Microsoft.Extensions.Options;

namespace Dawab.Mobile.Services;

public interface IAuthApiClient
{
    Task<MobileAuthResponse> LoginAsync(LoginDto request, CancellationToken cancellationToken = default);
    Task<MobileAuthResponse> RegisterAsync(RegisterDto request, CancellationToken cancellationToken = default);
    Task<MobileUser> GetCurrentUserAsync(CancellationToken cancellationToken = default);
}

public sealed class AuthApiClient(HttpClient httpClient, IOptions<ApiOptions> options) : IAuthApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly Uri? _baseAddress = Uri.TryCreate(options.Value.BaseUrl, UriKind.Absolute, out var address)
        && address.Scheme == Uri.UriSchemeHttps
            ? address
            : null;

    public async Task<MobileAuthResponse> LoginAsync(LoginDto request, CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        using var response = await httpClient.PostAsJsonAsync("api/v1/auth/login", request, JsonOptions, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw await CreateApiExceptionAsync(response, cancellationToken);
        }

        return await response.Content.ReadFromJsonAsync<MobileAuthResponse>(JsonOptions, cancellationToken)
            ?? throw new InvalidDataException("لم يرجع الخادم بيانات تسجيل الدخول المتوقعة.");
    }

    public async Task<MobileAuthResponse> RegisterAsync(RegisterDto request, CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        using var response = await httpClient.PostAsJsonAsync("api/v1/auth/register", request, JsonOptions, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw await CreateApiExceptionAsync(response, cancellationToken);
        }

        return await response.Content.ReadFromJsonAsync<MobileAuthResponse>(JsonOptions, cancellationToken)
            ?? throw new InvalidDataException("لم يرجع الخادم بيانات التسجيل المتوقعة.");
    }

    public async Task<MobileUser> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        using var response = await httpClient.GetAsync("api/v1/auth/me", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw await CreateApiExceptionAsync(response, cancellationToken);
        }

        return await response.Content.ReadFromJsonAsync<MobileUser>(JsonOptions, cancellationToken)
            ?? throw new InvalidDataException("لم يرجع الخادم بيانات الحساب المتوقعة.");
    }

    private void EnsureConfigured()
    {
        if (_baseAddress is null)
        {
            throw new InvalidOperationException("أدخل عنوان الخادم الصحيح باستخدام HTTPS في إعداد Api:BaseUrl قبل تشغيل التطبيق.");
        }

        httpClient.BaseAddress ??= _baseAddress;
    }

    private static async Task<ApiException> CreateApiExceptionAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var message = response.StatusCode == HttpStatusCode.Unauthorized
            ? "رقم الهاتف أو كلمة المرور غير صحيحة."
            : "تعذر إكمال الطلب. حاول مرة أخرى.";

        using var document = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        if (document.RootElement.TryGetProperty("title", out var title)
            && !string.IsNullOrWhiteSpace(title.GetString()))
        {
            message = title.GetString()!;
        }
        if (document.RootElement.TryGetProperty("detail", out var detail)
            && !string.IsNullOrWhiteSpace(detail.GetString()))
        {
            message = detail.GetString()!;
        }
        if (document.RootElement.TryGetProperty("errors", out var errors))
        {
            var validationMessages = errors.EnumerateObject()
                .SelectMany(error => error.Value.EnumerateArray())
                .Select(error => error.GetString())
                .Where(error => !string.IsNullOrWhiteSpace(error));
            var joinedErrors = string.Join(" ", validationMessages);
            if (!string.IsNullOrWhiteSpace(joinedErrors))
            {
                message = joinedErrors;
            }
        }

        return new ApiException(message, response.StatusCode);
    }
}

public sealed class ApiException(string message, HttpStatusCode statusCode) : Exception(message)
{
    public HttpStatusCode StatusCode { get; } = statusCode;
}

public sealed class AuthTokenHandler(IAuthSessionStore sessionStore) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = await sessionStore.GetAccessTokenAsync();
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await base.SendAsync(request, cancellationToken);
    }
}
