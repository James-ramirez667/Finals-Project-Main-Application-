using System.ComponentModel.DataAnnotations;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Components;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Maui.Storage;

namespace Main_Application.Services;

public sealed class SupportedEmailAddressAttribute : ValidationAttribute
{
    public const string ErrorMessageText = "Enter an existing email account.";

    public SupportedEmailAddressAttribute() : base(ErrorMessageText)
    {
    }

    public override bool IsValid(object? value)
    {
        if (value is null)
        {
            return true;
        }

        if (value is not string email)
        {
            return false;
        }

        return string.IsNullOrWhiteSpace(email) ||
               (new EmailAddressAttribute().IsValid(email) &&
                (email.EndsWith("@gmail.com", StringComparison.OrdinalIgnoreCase) ||
                 email.EndsWith("@yahoo.com", StringComparison.OrdinalIgnoreCase)));
    }
}

public class UserSession
{
    public int UserId { get; set; }
    public string Username { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Email { get; set; } = "";
    public string MobileNumber { get; set; } = "";
    public string Role { get; set; } = "";
    public string? DeliveryAddress { get; set; }
    public string? Municipality { get; set; }
    public string SellerStatus { get; set; } = "None";
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

public class RegisterModel
{
    public string Role { get; set; } = "Consumer";
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Email { get; set; } = "";
    public string MobileNumber { get; set; } = "";
    public string Password { get; set; } = "";
    public string ConfirmPassword { get; set; } = "";
    public bool AgreedToTerms { get; set; }
    public string Username { get; set; } = "";
}

public class LoginModel
{
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    public bool RememberMe { get; set; }
}

public class AuthService
{
    private readonly HttpClient _http;
    private readonly NavigationManager _navigation;
    public UserSession? CurrentUser { get; private set; }
    public event Action? OnAuthStateChanged;
    private const string RememberedSessionKey = "fairtax_remembered_user";

    public AuthService(IHttpClientFactory httpClientFactory, NavigationManager navigation)
    {
        _http = httpClientFactory.CreateClient("FarmApi");
        _navigation = navigation;
        RestoreSession();
    }

    public bool IsLoggedIn => CurrentUser is not null;

    public async Task<(bool Success, string ErrorMessage)> RegisterAsync(RegisterModel model)
    {
        if (string.IsNullOrWhiteSpace(model.Email) || !new SupportedEmailAddressAttribute().IsValid(model.Email))
        {
            return (false, SupportedEmailAddressAttribute.ErrorMessageText);
        }

        if (string.IsNullOrWhiteSpace(model.MobileNumber))
        {
            return (false, "Mobile number is required.");
        }

        try
        {
            var response = await _http.PostAsJsonAsync("api/users/register", model);
            if (response.IsSuccessStatusCode)
            {
                string warningMessage = "";
                try
                {
                    await SaveMobileNumberAsync(model.Email, model.MobileNumber.Trim());
                }
                catch (Exception ex)
                {
                    warningMessage = $"Your account was created, but this device could not save your mobile number: {ex.Message}";
                }

                var loginModel = new LoginModel
                {
                    Email = !string.IsNullOrWhiteSpace(model.Email) ? model.Email.Trim() : model.Username.Trim(),
                    Password = model.Password,
                    RememberMe = true
                };

                var (loginSuccess, loginError) = await LoginAsync(loginModel);
                if (loginSuccess)
                {
                    return (true, warningMessage);
                }

                return (false, string.IsNullOrWhiteSpace(loginError)
                    ? "Account created, but automatic sign-in failed. Please log in manually."
                    : loginError);
            }

            var error = await response.Content.ReadAsStringAsync();
            return (false, error.Trim('"'));
        }
        catch (Exception ex)
        {
            return (false, $"Connection failed: {ex.Message}");
        }
    }

    public async Task SaveDeliveryLocationAsync(string? deliveryAddress, string? municipality)
    {
        if (CurrentUser is null || string.IsNullOrWhiteSpace(deliveryAddress))
            return;

        try
        {
            var response = await _http.PutAsJsonAsync($"api/users/{CurrentUser.UserId}/location", new
            {
                DeliveryAddress = deliveryAddress.Trim(),
                Municipality = municipality?.Trim() ?? ""
            });

            if (response.IsSuccessStatusCode)
            {
                CurrentUser.DeliveryAddress = deliveryAddress.Trim();
                CurrentUser.Municipality = municipality?.Trim() ?? "";

                if (Preferences.Default.ContainsKey(RememberedSessionKey))
                {
                    Preferences.Default.Set(RememberedSessionKey, System.Text.Json.JsonSerializer.Serialize(CurrentUser));
                }

                OnAuthStateChanged?.Invoke();
            }
        }
        catch
        {

        }
    }
    public async Task RefreshSessionAsync()
    {
        if (CurrentUser is null) return;
        try
        {
            var latest = await _http.GetAsync($"api/users/{CurrentUser.UserId}");
            if (!latest.IsSuccessStatusCode)
                return;

            var rawJson = await latest.Content.ReadAsStringAsync();
            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };

            UserSession? updatedUser = null;

            using var doc = JsonDocument.Parse(rawJson);
            if (doc.RootElement.TryGetProperty("user", out var userElement) &&
                userElement.ValueKind == JsonValueKind.Object)
            {
                updatedUser = JsonSerializer.Deserialize<UserSession>(userElement.GetRawText(), options);
            }
            else
            {
                updatedUser = JsonSerializer.Deserialize<UserSession>(rawJson, options);
            }

            if (updatedUser is not null && updatedUser.UserId > 0)
            {
                if (string.IsNullOrWhiteSpace(updatedUser.MobileNumber))
                {
                    updatedUser.MobileNumber = GetMobileNumberFromAdditionalProperties(updatedUser);
                }

                if (string.IsNullOrWhiteSpace(updatedUser.MobileNumber))
                {
                    updatedUser.MobileNumber = CurrentUser.MobileNumber;
                }

                CurrentUser = updatedUser;

                if (Preferences.Default.ContainsKey(RememberedSessionKey))
                {
                    Preferences.Default.Set(RememberedSessionKey, JsonSerializer.Serialize(CurrentUser));
                }

                OnAuthStateChanged?.Invoke();
            }
        }
        catch
        {

        }
    }

    public async Task<(bool Success, string ErrorMessage)> LoginAsync(LoginModel model)
    {
        if (string.IsNullOrWhiteSpace(model.Email) || !new SupportedEmailAddressAttribute().IsValid(model.Email))
        {
            return (false, SupportedEmailAddressAttribute.ErrorMessageText);
        }

        try
        {
            var response = await _http.PostAsJsonAsync("api/users/login", model);
            if (response.IsSuccessStatusCode)
            {
                var user = await response.Content.ReadFromJsonAsync<UserSession>();
                if (user is null)
                {
                    return (false, "Sign in succeeded, but the user profile response was empty.");
                }

                if (string.IsNullOrWhiteSpace(user.MobileNumber))
                {
                    user.MobileNumber = GetMobileNumberFromAdditionalProperties(user);
                }

                if (string.IsNullOrWhiteSpace(user.MobileNumber))
                {
                    try
                    {
                        user.MobileNumber = await LoadMobileNumberAsync(model.Email);
                    }
                    catch (Exception ex)
                    {
                        return (false, $"Sign in succeeded, but the saved mobile number could not be loaded: {ex.Message}");
                    }
                }

                if (model.RememberMe)
                {
                    Preferences.Default.Set(RememberedSessionKey, System.Text.Json.JsonSerializer.Serialize(user));
                }
                else
                {
                    Preferences.Default.Remove(RememberedSessionKey);
                }

                CurrentUser = user;
                OnAuthStateChanged?.Invoke();
                return (true, "");
            }

            return (false, "Invalid email or password.");
        }
        catch (Exception ex)
        {
            return (false, $"Connection failed: {ex.Message}");
        }
    }

    public async Task<(bool Success, string Message)> RequestFarmerAccessAsync()
    {
        if (CurrentUser is null)
        {
            return (false, "You must be signed in to request farmer access.");
        }

        if (string.Equals(CurrentUser.SellerStatus, "Pending", StringComparison.OrdinalIgnoreCase))
        {
            return (false, "Your farmer access request is already pending admin review.");
        }

        try
        {
            using var response = await _http.PostAsync($"api/users/{CurrentUser.UserId}/become-farmer", null);
            if (response.IsSuccessStatusCode)
            {
                var result = await response.Content.ReadFromJsonAsync<UserSession>();
                if (result is null || string.IsNullOrWhiteSpace(result.SellerStatus))
                {
                    return (false, "The request was accepted, but the API response did not include its status. Refresh your account before submitting again.");
                }

                CurrentUser.Role = result.Role;
                CurrentUser.SellerStatus = result.SellerStatus;
                if (Preferences.Default.ContainsKey(RememberedSessionKey))
                {
                    Preferences.Default.Set(RememberedSessionKey, JsonSerializer.Serialize(CurrentUser));
                }

                OnAuthStateChanged?.Invoke();
                return (true, result.SellerStatus.Equals("Pending", StringComparison.OrdinalIgnoreCase)
                    ? "Your request was sent to the admin team for review."
                    : result.SellerStatus.Equals("Approved", StringComparison.OrdinalIgnoreCase)
                        ? "Your account is already approved as a Farmer / Producer."
                        : $"The API returned status: {result.SellerStatus}.");
            }

            var errorText = await response.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(errorText)
                ? $"Could not submit request (HTTP {(int)response.StatusCode} {response.ReasonPhrase})."
                : errorText.Trim('"'));
        }
        catch (Exception ex)
        {
            return (false, $"Connection failed: {ex.Message}");
        }
    }

    public async Task<(bool Success, string ErrorMessage)> UpdateCurrentProfileAsync(string firstName, string lastName, string mobileNumber)
    {
        if (CurrentUser is null)
        {
            return (false, "Sign in before updating your profile.");
        }

        if (Preferences.Default.ContainsKey(RememberedSessionKey))
        {
            Preferences.Default.Set(RememberedSessionKey, System.Text.Json.JsonSerializer.Serialize(CurrentUser));
        }

        try
        {
            var payload = new
            {
                FirstName = firstName,
                LastName = lastName,
                MobileNumber = mobileNumber
            };

            var response = await _http.PutAsJsonAsync($"api/users/{CurrentUser.UserId}", payload);
            if (response.IsSuccessStatusCode)
            {
                var updated = await response.Content.ReadFromJsonAsync<UserSession>();
                if (updated is not null)
                {
                    CurrentUser = updated;
                    if (Preferences.Default.ContainsKey(RememberedSessionKey))
                    {
                        Preferences.Default.Set(RememberedSessionKey, JsonSerializer.Serialize(CurrentUser));
                    }
                    OnAuthStateChanged?.Invoke();
                }
                return (true, "Your personal information has been saved.");
            }

            var error = await response.Content.ReadAsStringAsync();
            return (false, error.Trim('"'));
        }

        catch (Exception ex)
        {
            return (false, $"Failed to save profile: {ex.Message}");
        }
    }

    private static string GetMobileStorageKey(string email) =>
        $"fairtax.mobile.{Uri.EscapeDataString(email.Trim().ToLowerInvariant())}";

    private static async Task SaveMobileNumberAsync(string email, string mobileNumber)
    {
        var key = GetMobileStorageKey(email);
        Exception? secureStorageException = null;
        Exception? preferencesException = null;

        try
        {
            await SecureStorage.Default.SetAsync(key, mobileNumber);
        }
        catch (Exception ex)
        {
            secureStorageException = ex;
        }

        try
        {
            Preferences.Default.Set(key, mobileNumber);
        }
        catch (Exception ex)
        {
            preferencesException = ex;
        }

        if (secureStorageException is not null && preferencesException is not null)
        {
            throw new AggregateException("Secure and local mobile-number storage both failed.", secureStorageException, preferencesException);
        }
    }

    private static async Task<string> LoadMobileNumberAsync(string email)
    {
        var key = GetMobileStorageKey(email);
        try
        {
            var mobileNumber = await SecureStorage.Default.GetAsync(key);
            if (!string.IsNullOrWhiteSpace(mobileNumber))
            {
                return mobileNumber;
            }
        }
        catch (Exception secureStorageException)
        {
            try
            {
                return Preferences.Default.Get(key, "");
            }
            catch (Exception preferencesException)
            {
                throw new AggregateException("Secure and local mobile-number storage could not be read.", secureStorageException, preferencesException);
            }
        }

        return Preferences.Default.Get(key, "");
    }

    private static string GetMobileNumberFromAdditionalProperties(UserSession user)
    {
        if (user.AdditionalProperties is null)
        {
            return "";
        }

        foreach (var property in user.AdditionalProperties)
        {
            if (property.Key.Equals("phone", StringComparison.OrdinalIgnoreCase) ||
                property.Key.Equals("phoneNumber", StringComparison.OrdinalIgnoreCase) ||
                property.Key.Equals("phone_number", StringComparison.OrdinalIgnoreCase) ||
                property.Key.Equals("mobile", StringComparison.OrdinalIgnoreCase) ||
                property.Key.Equals("mobileNumber", StringComparison.OrdinalIgnoreCase) ||
                property.Key.Equals("mobile_number", StringComparison.OrdinalIgnoreCase) ||
                property.Key.Equals("contactNumber", StringComparison.OrdinalIgnoreCase))
            {
                var mobileNumber = property.Value.ValueKind == JsonValueKind.String
                    ? property.Value.GetString()
                    : null;
                if (!string.IsNullOrWhiteSpace(mobileNumber))
                {
                    return mobileNumber;
                }
            }
        }

        return "";
    }

    private void RestoreSession()
    {
        try
        {
            var json = Preferences.Default.Get(RememberedSessionKey, string.Empty);
            if (!string.IsNullOrWhiteSpace(json))
            {
                var savedUser = System.Text.Json.JsonSerializer.Deserialize<UserSession>(json);
                if (savedUser is not null && savedUser.UserId > 0)
                {
                    CurrentUser = savedUser;
                }
            }
        }
        catch
        {
            Preferences.Default.Remove(RememberedSessionKey);
        }
    }

    public void Logout()
    {
        CurrentUser = null;
        Preferences.Default.Remove(RememberedSessionKey);
        OnAuthStateChanged?.Invoke();

        var currentPath = new Uri(_navigation.Uri).AbsolutePath;
        if (currentPath != "/")
        {
            _navigation.NavigateTo("/");
        }
    }
}
