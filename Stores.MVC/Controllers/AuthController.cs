using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using InventoryManagementSystem.Application.Common;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Application.Interfaces;

namespace Stores.MVC.Controllers;

public class AuthController : Controller
{
    private readonly IUnit4AuthService _authService;
    private readonly IUnit4SessionContext _sessionContext;
    private readonly Unit4Settings _settings;

    public AuthController(
        IUnit4AuthService authService,
        IUnit4SessionContext sessionContext,
        Unit4Settings settings)
    {
        _authService = authService ?? throw new ArgumentNullException(nameof(authService));
        _sessionContext = sessionContext ?? throw new ArgumentNullException(nameof(sessionContext));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return LocalRedirect(returnUrl ?? "/");
        }

        ViewData["ReturnUrl"] = returnUrl;
        var model = new Unit4LoginDto
        {
            Client = !string.IsNullOrWhiteSpace(_sessionContext.Client) ? _sessionContext.Client : _settings.CompanyId,
            AuthMode = "Unit4 application authentication"
        };
        return View(model);
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("AuthRateLimit")]
    public async Task<IActionResult> Login(Unit4LoginDto model, string? returnUrl = null, CancellationToken cancellationToken = default)
    {
        ViewData["ReturnUrl"] = returnUrl;

        if (string.IsNullOrWhiteSpace(model.Client))
        {
            model.Client = _settings.CompanyId;
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _authService.ValidateAndLoginAsync(model, cancellationToken);
        if (result.IsFailure)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Invalid Unit4 credentials or client.");
            return View(model);
        }

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.Name, result.Value.Username),
            new Claim("Client", result.Value.Client),
            new Claim("AuthMode", model.AuthMode ?? "Unit4 application authentication")
        };

        var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var authProperties = new AuthenticationProperties
        {
            IsPersistent = true,
            ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
        };

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(claimsIdentity),
            authProperties);

        // Store active session credentials on the server session (encrypted via DataProtection)
        _sessionContext.Username = result.Value.Username;
        _sessionContext.Password = model.Password;
        _sessionContext.Client = result.Value.Client;

        TempData["Success"] = $"Welcome, {result.Value.Username}! Authenticated via Unit4 ERP (Client: {result.Value.Client}).";

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction("Index", "Dashboard");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        HttpContext.Session.Clear();

        _sessionContext.Username = null;
        _sessionContext.Password = null;
        _sessionContext.Client = null;

        TempData["Success"] = "You have been safely logged out.";
        return RedirectToAction(nameof(Login));
    }
}
