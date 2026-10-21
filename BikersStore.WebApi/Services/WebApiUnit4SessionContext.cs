using Microsoft.AspNetCore.Http;
using SalesManagementSystem.Application.Interfaces;

namespace BikersStore.WebApi.Services;

public class WebApiUnit4SessionContext : IUnit4SessionContext
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private string? _explicitUsername;
    private string? _explicitPassword;
    private string? _explicitClient;

    public WebApiUnit4SessionContext(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string? Username
    {
        get => _explicitUsername 
               ?? _httpContextAccessor.HttpContext?.Request.Headers["X-Unit4-Username"].ToString();
        set => _explicitUsername = value;
    }

    public string? Password
    {
        get => _explicitPassword 
               ?? _httpContextAccessor.HttpContext?.Request.Headers["X-Unit4-Password"].ToString();
        set => _explicitPassword = value;
    }

    public string? Client
    {
        get => _explicitClient 
               ?? _httpContextAccessor.HttpContext?.Request.Headers["X-Unit4-Client"].ToString();
        set => _explicitClient = value;
    }
}
