using System;
using System.Threading;
using System.Threading.Tasks;
using InventoryManagementSystem.Application.Common;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Application.Interfaces;
using InventoryManagementSystem.Domain.Common;

namespace InventoryManagementSystem.Application.Services;

public class Unit4AuthService : IUnit4AuthService
{
    private readonly IUnit4SupplierClient _unit4Client;
    private readonly IUnit4SessionContext _sessionContext;
    private readonly Unit4Settings _settings;

    public Unit4AuthService(
        IUnit4SupplierClient unit4Client,
        IUnit4SessionContext sessionContext,
        Unit4Settings settings)
    {
        _unit4Client = unit4Client ?? throw new ArgumentNullException(nameof(unit4Client));
        _sessionContext = sessionContext ?? throw new ArgumentNullException(nameof(sessionContext));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    public async Task<Result<Unit4UserDto>> ValidateAndLoginAsync(Unit4LoginDto loginDto, CancellationToken cancellationToken = default)
    {
        if (loginDto == null || string.IsNullOrWhiteSpace(loginDto.Username) || string.IsNullOrWhiteSpace(loginDto.Password))
        {
            return Result.Failure<Unit4UserDto>("Username and password are required.");
        }

        var client = !string.IsNullOrWhiteSpace(loginDto.Client)
            ? loginDto.Client.Trim()
            : _settings.CompanyId.Trim();

        if (string.IsNullOrWhiteSpace(client))
        {
            return Result.Failure<Unit4UserDto>("Unit4 client/company code is required.");
        }

        var username = loginDto.Username.Trim();
        var password = loginDto.Password;

        var validationResult = await _unit4Client.ValidateCredentialsAsync(username, password, client, cancellationToken);
        if (validationResult.IsFailure)
        {
            return Result.Failure<Unit4UserDto>(validationResult.ErrorMessage ?? "Invalid Unit4 credentials.");
        }

        // Initialize session context for downstream operations in this scope
        _sessionContext.Username = username;
        _sessionContext.Password = password;
        _sessionContext.Client = client;

        return Result.Success(new Unit4UserDto
        {
            Username = username,
            Client = client,
            IsAuthenticated = true,
            Message = "Authentication successful."
        });
    }
}
