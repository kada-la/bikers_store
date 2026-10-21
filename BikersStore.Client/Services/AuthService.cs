using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.JSInterop;
using SalesManagementSystem.Application.DTOs;

namespace BikersStore.Client.Services;

public class AuthService
{
    private readonly HttpClient _http;
    private readonly IJSRuntime _js;

    public event Action? OnChange;

    public string? Username { get; private set; }
    public string Client { get; private set; } = "GG";
    public string? Password { get; private set; }
    public bool IsAuthenticated => !string.IsNullOrWhiteSpace(Username);
    public bool IsInitialized { get; private set; }

    public AuthService(HttpClient http, IJSRuntime js)
    {
        _http = http;
        _js = js;
    }

    public async Task InitializeAsync()
    {
        if (IsInitialized) return;

        try
        {
            var storedUser = await _js.InvokeAsync<string?>("localStorage.getItem", "unit4_user");
            var storedClient = await _js.InvokeAsync<string?>("localStorage.getItem", "unit4_client");
            var storedPass = await _js.InvokeAsync<string?>("sessionStorage.getItem", "unit4_pass");

            if (!string.IsNullOrWhiteSpace(storedUser))
            {
                Username = storedUser;
                Client = !string.IsNullOrWhiteSpace(storedClient) ? storedClient : "GG";
                Password = storedPass;
                ApplyHeaders();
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
            if (result == null || !result.IsAuthenticated)
            {
                return (false, "Authentication was not confirmed by the server.");
            }

            Username = result.Username;
            Client = !string.IsNullOrWhiteSpace(result.Client) ? result.Client : "GG";
            Password = loginDto.Password;

            ApplyHeaders();

            try
            {
                await _js.InvokeVoidAsync("localStorage.setItem", "unit4_user", Username);
                await _js.InvokeVoidAsync("localStorage.setItem", "unit4_client", Client);
                await _js.InvokeVoidAsync("sessionStorage.setItem", "unit4_pass", Password ?? string.Empty);
            }
            catch
            {
                // In case local storage is disabled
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
        Password = null;
        Client = "GG";

        _http.DefaultRequestHeaders.Remove("X-Unit4-Username");
        _http.DefaultRequestHeaders.Remove("X-Unit4-Password");
        _http.DefaultRequestHeaders.Remove("X-Unit4-Client");

        try
        {
            await _js.InvokeVoidAsync("localStorage.removeItem", "unit4_user");
            await _js.InvokeVoidAsync("localStorage.removeItem", "unit4_client");
            await _js.InvokeVoidAsync("sessionStorage.removeItem", "unit4_pass");
        }
        catch
        {
            // Ignore storage clearing exceptions
        }

        NotifyStateChanged();
    }

    private void ApplyHeaders()
    {
        if (!string.IsNullOrWhiteSpace(Username))
        {
            _http.DefaultRequestHeaders.Remove("X-Unit4-Username");
            _http.DefaultRequestHeaders.Add("X-Unit4-Username", Username);
        }

        if (!string.IsNullOrWhiteSpace(Password))
        {
            _http.DefaultRequestHeaders.Remove("X-Unit4-Password");
            _http.DefaultRequestHeaders.Add("X-Unit4-Password", Password);
        }

        if (!string.IsNullOrWhiteSpace(Client))
        {
            _http.DefaultRequestHeaders.Remove("X-Unit4-Client");
            _http.DefaultRequestHeaders.Add("X-Unit4-Client", Client);
        }
    }

    private void NotifyStateChanged() => OnChange?.Invoke();
}
