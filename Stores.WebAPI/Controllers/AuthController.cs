using System;
using System.Threading;
using System.Threading.Tasks;
using Stores.WebAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using InventoryManagementSystem.Application.Common;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Application.Interfaces;

namespace Stores.WebAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IUnit4AuthService _authService;
    private readonly IUnit4SessionContext _sessionContext;
    private readonly JwtTokenService _jwtTokenService;
    private readonly Unit4Settings _settings;

    public AuthController(
        IUnit4AuthService authService,
        IUnit4SessionContext sessionContext,
        JwtTokenService jwtTokenService,
        Unit4Settings settings)
    {
        _authService = authService ?? throw new ArgumentNullException(nameof(authService));
        _sessionContext = sessionContext ?? throw new ArgumentNullException(nameof(sessionContext));
        _jwtTokenService = jwtTokenService ?? throw new ArgumentNullException(nameof(jwtTokenService));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    /// <summary>
    /// Validates Unit4 ERP credentials for an employee and issues a signed JWT bearer token.
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("AuthRateLimit")]
    [ProducesResponseType(typeof(Unit4UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Login([FromBody] Unit4LoginDto model, CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        if (string.IsNullOrWhiteSpace(model.Client))
        {
            model.Client = _settings.CompanyId;
        }

        var result = await _authService.ValidateAndLoginAsync(model, cancellationToken);
        if (result.IsFailure)
        {
            return BadRequest(new { message = result.ErrorMessage });
        }

        var userDto = result.Value;
        userDto.Token = _jwtTokenService.CreateToken(userDto.Username, model.Password, userDto.Client);

        return Ok(userDto);
    }

    /// <summary>
    /// Returns the current active session authentication status.
    /// </summary>
    [HttpGet("status")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(Unit4UserDto), StatusCodes.Status200OK)]
    public IActionResult GetStatus()
    {
        var username = _sessionContext.Username;
        var client = !string.IsNullOrWhiteSpace(_sessionContext.Client)
            ? _sessionContext.Client
            : _settings.CompanyId;

        return Ok(new Unit4UserDto
        {
            Username = username ?? string.Empty,
            Client = client,
            IsAuthenticated = !string.IsNullOrWhiteSpace(username)
        });
    }
}
