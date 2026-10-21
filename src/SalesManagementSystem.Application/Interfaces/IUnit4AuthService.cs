using System.Threading;
using System.Threading.Tasks;
using SalesManagementSystem.Application.DTOs;
using SalesManagementSystem.Domain.Common;

namespace SalesManagementSystem.Application.Interfaces;

public interface IUnit4AuthService
{
    Task<Result<Unit4UserDto>> ValidateAndLoginAsync(Unit4LoginDto loginDto, CancellationToken cancellationToken = default);
}
