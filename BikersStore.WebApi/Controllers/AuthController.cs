using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SalesManagementSystem.Application.DTOs;
using SalesManagementSystem.Application.Interfaces;

namespace BikersStore.WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IUnit4AuthService _authService;
    private readonly IUnit4SessionContext _sessionContext;

    public AuthController(IUnit4AuthService authService, IUnit4SessionContext sessionContext)
    {
        _authService = authService ?? throw new ArgumentNullException(nameof(authService));
        _sessionContext = sessionContext ?? throw new ArgumentNullException(nameof(sessionContext));
    }

    /// <summary>
    /// Validates Unit4 ERP credentials for an employee and initiates session.
    /// </summary>
    [HttpPost("login")]
    [ProducesResponseType(typeof(Unit4UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Login([FromBody] Unit4LoginDto model, CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var result = await _authService.ValidateAndLoginAsync(model, cancellationToken);
        if (result.IsFailure)
        {
            return BadRequest(new { message = result.ErrorMessage });
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Returns the current active session authentication status.
    /// </summary>
    [HttpGet("status")]
    [ProducesResponseType(typeof(Unit4UserDto), StatusCodes.Status200OK)]
    public IActionResult GetStatus()
    {
        var username = _sessionContext.Username;
        var client = _sessionContext.Client ?? "GG";

        return Ok(new Unit4UserDto
        {
            Username = username ?? string.Empty,
            Client = client,
            IsAuthenticated = !string.IsNullOrWhiteSpace(username)
        });
    }
}
