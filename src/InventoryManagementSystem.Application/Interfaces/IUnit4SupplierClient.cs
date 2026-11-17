using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using InventoryManagementSystem.Application.Common;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Domain.Common;

namespace InventoryManagementSystem.Application.Interfaces;

public interface IUnit4SupplierClient
{
    Task<Result<Unit4SupplierDto>> CreateSupplierAsync(Unit4SupplierDto dto, CancellationToken cancellationToken = default);
    Task<Result<Unit4SupplierDto>> GetSupplierAsync(string supplierId, string? companyId = null, CancellationToken cancellationToken = default);
    Task<Result> CloseSupplierAsync(string supplierId, string? companyId = null, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<Unit4SupplierDto>>> SearchSuppliersAsync(string? filter = null, int offset = 0, int limit = 50, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CodeDescriptionOption>>> GetSupplierGroupsAsync(string? companyId = null, CancellationToken cancellationToken = default);
    Task<Result<bool>> ValidateCredentialsAsync(string username, string password, string? client = null, CancellationToken cancellationToken = default);
}
