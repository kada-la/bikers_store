using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using InventoryManagementSystem.Application.Common;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Domain.Common;

namespace InventoryManagementSystem.Application.Interfaces;

public interface ISupplierService
{
    Task<Result<IReadOnlyList<SupplierListDto>>> GetAllAsync(bool liveErp = false, int offset = 0, int limit = 50, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SupplierListDto>> SearchAsync(string searchTerm, CancellationToken cancellationToken = default);
    Task<Result<SupplierDetailsDto?>> GetByIdAsync(string supplierId, bool fromErp = false, CancellationToken cancellationToken = default);
    Task<Result<SupplierDetailsDto>> CreateAsync(CreateSupplierDto dto, CancellationToken cancellationToken = default);
    Task<Result> UpdateAsync(string supplierId, UpdateSupplierDto dto, CancellationToken cancellationToken = default);
    Task<Result> CloseAsync(string supplierId, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CodeDescriptionOption>>> GetSupplierGroupsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SupplierLookupDto>> GetLookupAsync(CancellationToken cancellationToken = default);
    Task<Result> AssignProductAsync(string supplierId, string productId, CancellationToken cancellationToken = default);
    Task<Result> UnassignProductAsync(string supplierId, string productId, CancellationToken cancellationToken = default);
}
