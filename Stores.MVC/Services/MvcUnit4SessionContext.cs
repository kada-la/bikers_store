using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using InventoryManagementSystem.Application.Interfaces;

namespace Stores.MVC.Services;

public class MvcUnit4SessionContext : IUnit4SessionContext
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IDataProtector _protector;

    public MvcUnit4SessionContext(
        IHttpContextAccessor httpContextAccessor,
        IDataProtectionProvider dataProtectionProvider)
    {
        _httpContextAccessor = httpContextAccessor;
        _protector = dataProtectionProvider.CreateProtector("Stores.MVC.Mvc.Unit4SessionCredentials.v1");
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
        get
        {
            var protectedValue = _httpContextAccessor.HttpContext?.Session.GetString("Unit4_Password");
            if (string.IsNullOrWhiteSpace(protectedValue))
                return null;

            try
            {
                return _protector.Unprotect(protectedValue);
            }
            catch
            {
                return null;
            }
        }
        set
        {
            if (!string.IsNullOrWhiteSpace(value))
                _httpContextAccessor.HttpContext?.Session.SetString("Unit4_Password", _protector.Protect(value));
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
