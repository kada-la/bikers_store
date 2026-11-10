using Microsoft.AspNetCore.Http;
using SalesManagementSystem.Application.Interfaces;

namespace BikersStore.WebApi.Services;

public class WebApiUnit4SessionContext : IUnit4SessionContext
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly JwtTokenService _jwtTokenService;
    private string? _explicitUsername;
    private string? _explicitPassword;
    private string? _explicitClient;

    public WebApiUnit4SessionContext(
        IHttpContextAccessor httpContextAccessor,
        JwtTokenService jwtTokenService)
    {
        _httpContextAccessor = httpContextAccessor;
        _jwtTokenService = jwtTokenService;
    }

    public string? Username
    {
        get => _explicitUsername
               ?? _httpContextAccessor.HttpContext?.User.Identity?.Name;
        set => _explicitUsername = value;
    }

    public string? Password
    {
        get => _explicitPassword
               ?? _jwtTokenService.UnprotectPassword(
                   _httpContextAccessor.HttpContext?.User.FindFirst("u4_cred")?.Value);
        set => _explicitPassword = value;
    }

    public string? Client
    {
        get => _explicitClient
               ?? _httpContextAccessor.HttpContext?.User.FindFirst("Client")?.Value;
        set => _explicitClient = value;
    }
}
