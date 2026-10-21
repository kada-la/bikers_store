using Microsoft.AspNetCore.Http;
using SalesManagementSystem.Application.Interfaces;

namespace BikersStore.Services;

public class MvcUnit4SessionContext : IUnit4SessionContext
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public MvcUnit4SessionContext(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string? Username
    {
        get => _httpContextAccessor.HttpContext?.Session.GetString("Unit4_Username")
               ?? _httpContextAccessor.HttpContext?.User.Identity?.Name;
        set
        {
            if (value != null)
                _httpContextAccessor.HttpContext?.Session.SetString("Unit4_Username", value);
            else
                _httpContextAccessor.HttpContext?.Session.Remove("Unit4_Username");
        }
    }

    public string? Password
    {
        get => _httpContextAccessor.HttpContext?.Session.GetString("Unit4_Password");
        set
        {
            if (value != null)
                _httpContextAccessor.HttpContext?.Session.SetString("Unit4_Password", value);
            else
                _httpContextAccessor.HttpContext?.Session.Remove("Unit4_Password");
        }
    }

    public string? Client
    {
        get => _httpContextAccessor.HttpContext?.Session.GetString("Unit4_Client")
               ?? _httpContextAccessor.HttpContext?.User.FindFirst("Client")?.Value;
        set
        {
            if (value != null)
                _httpContextAccessor.HttpContext?.Session.SetString("Unit4_Client", value);
            else
                _httpContextAccessor.HttpContext?.Session.Remove("Unit4_Client");
        }
    }
}
