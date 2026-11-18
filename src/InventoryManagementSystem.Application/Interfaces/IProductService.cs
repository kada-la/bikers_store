using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Domain.Common;

namespace InventoryManagementSystem.Application.Interfaces;

public interface IProductService
{
    Task<IReadOnlyList<ProductListDto>> GetAllAsync(bool includeInactive = true);
    Task<IReadOnlyList<ProductListDto>> SearchAndFilterAsync(
        string? searchTerm,
        string? categoryId,
        bool includeInactive = true,
        string? warehouseCode = null,
        bool? onlyStocked = null);
    Task<ProductDetailsDto?> GetDetailsAsync(string id);
    Task<ProductEditDto?> GetForEditAsync(string id);
    Task<IReadOnlyList<ProductLookupDto>> GetAvailableForSaleLookupAsync();
    Task<ProductLookupDto?> GetProductLookupByIdAsync(string id);
    Task<Result<string>> CreateAsync(ProductCreateDto model);
    Task<Result> UpdateAsync(ProductEditDto model);
    Task<Result> SoftDeleteAsync(string id);
    Task<Result> ReactivateAsync(string id);
    Task<Result<CatalogSyncSummaryDto>> SyncCatalogFromErpAsync(
        string? warehouseFilter = null,
        bool onlyStocked = false,
        CancellationToken cancellationToken = default);
    Task<Result<ProductDetailsDto>> SyncProductByIdFromErpAsync(
        string productId,
        CancellationToken cancellationToken = default);
}
