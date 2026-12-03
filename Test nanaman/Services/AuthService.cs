using System.Net.Http.Json;

namespace Fairtax.Services;

public class UserSession
{
    public int UserId { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Email { get; set; } = "";
    public string MobileNumber { get; set; } = "";
    public string Role { get; set; } = "";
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
}

public class LoginModel
{
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
}

public class AuthService
{
    private readonly HttpClient _http;
    public UserSession? CurrentUser { get; private set; }
    public event Action? OnAuthStateChanged;

    public AuthService(IHttpClientFactory httpClientFactory)
    {
        _http = httpClientFactory.CreateClient("FarmApi");
    }

    public bool IsLoggedIn => CurrentUser is not null;
    public bool IsFarmerOrProducer =>
        CurrentUser?.Role?.Contains("Farmer", StringComparison.OrdinalIgnoreCase) == true ||
        CurrentUser?.Role?.Contains("Producer", StringComparison.OrdinalIgnoreCase) == true;

    public async Task<(bool Success, string ErrorMessage)> RegisterAsync(RegisterModel model)
    {
        try
        {
            var response = await _http.PostAsJsonAsync("api/users/register", model);
            if (response.IsSuccessStatusCode)
            {
                return (true, "");
            }

            var error = await response.Content.ReadAsStringAsync();
            return (false, error.Trim('"'));
        }
        catch (Exception ex)
        {
            return (false, $"Connection failed: {ex.Message}");
        }
    }

    public async Task<(bool Success, string ErrorMessage)> LoginAsync(LoginModel model)
    {
        try
        {
            var response = await _http.PostAsJsonAsync("api/users/login", model);
            if (response.IsSuccessStatusCode)
            {
                CurrentUser = await response.Content.ReadFromJsonAsync<UserSession>();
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

    public void Logout()
    {
        CurrentUser = null;
        OnAuthStateChanged?.Invoke();
    }
}
