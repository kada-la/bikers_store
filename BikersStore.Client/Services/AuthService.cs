using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.JSInterop;
using SalesManagementSystem.Application.DTOs;

namespace BikersStore.Client.Services;

public class AuthService
{
    private readonly HttpClient _http;
    private readonly IJSRuntime _js;
    private readonly string _defaultClient;

    public event Action? OnChange;

    public string? Username { get; private set; }
    public string Client { get; private set; }
    public string? Token { get; private set; }
    public bool IsAuthenticated => !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(Token);
    public bool IsInitialized { get; private set; }

    public AuthService(HttpClient http, IJSRuntime js, IConfiguration configuration)
    {
        _http = http;
        _js = js;
        _defaultClient = configuration["Unit4:CompanyId"] ?? configuration["Unit4:DefaultClient"] ?? string.Empty;
        Client = _defaultClient;
    }

    public async Task InitializeAsync()
    {
        if (IsInitialized) return;

        try
        {
            var storedUser = await _js.InvokeAsync<string?>("sessionStorage.getItem", "unit4_user");
            var storedClient = await _js.InvokeAsync<string?>("sessionStorage.getItem", "unit4_client");
            var storedToken = await _js.InvokeAsync<string?>("sessionStorage.getItem", "unit4_jwt");

            if (!string.IsNullOrWhiteSpace(storedUser) && !string.IsNullOrWhiteSpace(storedToken))
            {
                Username = storedUser;
                Client = !string.IsNullOrWhiteSpace(storedClient) ? storedClient : _defaultClient;
                Token = storedToken;
                ApplyBearerHeader();
            }
        }
        catch
        {
            // Browser storage access fallback (e.g. during pre-render or incognito restrictions)
        }
        finally
        {
            IsInitialized = true;
            NotifyStateChanged();
        }
    }

    public async Task<(bool Success, string? ErrorMessage)> LoginAsync(Unit4LoginDto loginDto)
    {
        try
        {
            var response = await _http.PostAsJsonAsync("api/auth/login", loginDto);
            if (!response.IsSuccessStatusCode)
            {
                var error = await ApiErrorMessage.ReadAsync(response);
                return (false, error);
            }

            var result = await response.Content.ReadFromJsonAsync<Unit4UserDto>();
            if (result == null || !result.IsAuthenticated || string.IsNullOrWhiteSpace(result.Token))
            {
                return (false, "Authentication token was not issued by the server.");
            }

            Username = result.Username;
            Client = !string.IsNullOrWhiteSpace(result.Client) ? result.Client : _defaultClient;
            Token = result.Token;

            ApplyBearerHeader();

            try
            {
                // Clean up any legacy plaintext keys if present
                await _js.InvokeVoidAsync("localStorage.removeItem", "unit4_user");
                await _js.InvokeVoidAsync("localStorage.removeItem", "unit4_client");
                await _js.InvokeVoidAsync("sessionStorage.removeItem", "unit4_pass");

                await _js.InvokeVoidAsync("sessionStorage.setItem", "unit4_user", Username);
                await _js.InvokeVoidAsync("sessionStorage.setItem", "unit4_client", Client);
                await _js.InvokeVoidAsync("sessionStorage.setItem", "unit4_jwt", Token);
            }
            catch
            {
                // In case session storage is disabled
            }

            NotifyStateChanged();
            return (true, null);
        }
        catch (HttpRequestException ex)
        {
            return (false, $"Network error connecting to API: {ex.Message}");
        }
    }

    public async Task LogoutAsync()
    {
        Username = null;
        Token = null;
        Client = _defaultClient;

        _http.DefaultRequestHeaders.Authorization = null;

        try
        {
            await _js.InvokeVoidAsync("localStorage.removeItem", "unit4_user");
            await _js.InvokeVoidAsync("localStorage.removeItem", "unit4_client");
            await _js.InvokeVoidAsync("sessionStorage.removeItem", "unit4_pass");
            await _js.InvokeVoidAsync("sessionStorage.removeItem", "unit4_user");
            await _js.InvokeVoidAsync("sessionStorage.removeItem", "unit4_client");
            await _js.InvokeVoidAsync("sessionStorage.removeItem", "unit4_jwt");
        }
        catch
        {
            // Ignore storage clearing exceptions
        }

        NotifyStateChanged();
    }

    private void ApplyBearerHeader()
    {
        if (!string.IsNullOrWhiteSpace(Token))
        {
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        }
    }

    private void NotifyStateChanged() => OnChange?.Invoke();
}
