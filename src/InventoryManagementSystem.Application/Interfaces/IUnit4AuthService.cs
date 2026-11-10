using System.Threading;
using System.Threading.Tasks;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Domain.Common;

namespace InventoryManagementSystem.Application.Interfaces;

public interface IUnit4AuthService
{
    Task<Result<Unit4UserDto>> ValidateAndLoginAsync(Unit4LoginDto loginDto, CancellationToken cancellationToken = default);
}
