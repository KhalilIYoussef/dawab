using System.Globalization;
using System.Text.Json;
using Dawab.Mobile.Models;

namespace Dawab.Mobile.Services;

public interface IAuthSessionStore
{
    Task SaveAsync(MobileAuthResponse response);
    Task<string?> GetAccessTokenAsync();
    Task<MobileUser?> GetUserAsync();
    Task ClearAsync();
}

public sealed class AuthSessionStore : IAuthSessionStore
{
    private const string AccessTokenKey = "dawab_access_token";
    private const string ExpiresAtKey = "dawab_access_token_expires_at";
    private const string UserKey = "dawab_current_user";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task SaveAsync(MobileAuthResponse response)
    {
        await SecureStorage.Default.SetAsync(ExpiresAtKey,
            response.ExpiresAtUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
        await SecureStorage.Default.SetAsync(UserKey, JsonSerializer.Serialize(response.User, JsonOptions));
        await SecureStorage.Default.SetAsync(AccessTokenKey, response.AccessToken);
    }

    public async Task<string?> GetAccessTokenAsync()
    {
        var token = await SecureStorage.Default.GetAsync(AccessTokenKey);
        var expiresAtValue = await SecureStorage.Default.GetAsync(ExpiresAtKey);
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        if (!DateTimeOffset.TryParse(expiresAtValue, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out var expiresAt)
            || expiresAt <= DateTimeOffset.UtcNow)
        {
            await ClearAsync();
            return null;
        }

        return token;
    }

    public async Task<MobileUser?> GetUserAsync()
    {
        var value = await SecureStorage.Default.GetAsync(UserKey);
        return string.IsNullOrWhiteSpace(value)
            ? null
            : JsonSerializer.Deserialize<MobileUser>(value, JsonOptions);
    }

    public Task ClearAsync()
    {
        SecureStorage.Default.Remove(AccessTokenKey);
        SecureStorage.Default.Remove(ExpiresAtKey);
        SecureStorage.Default.Remove(UserKey);
        return Task.CompletedTask;
    }
}
