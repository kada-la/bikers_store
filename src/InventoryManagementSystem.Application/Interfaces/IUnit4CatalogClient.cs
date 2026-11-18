using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Domain.Common;

namespace InventoryManagementSystem.Application.Interfaces;

/// <summary>
/// Client for reading Unit4 ERP master catalog, product groups, stock levels, and purchase prices.
/// </summary>
public interface IUnit4CatalogClient
{
    Task<Result<IReadOnlyList<Unit4ProductGroupInfoDto>>> GetProductGroupsAsync(
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<Unit4ProductObjectDto>>> GetProductsAsync(
        string? productGroup = null,
        string? warehouse = null,
        bool onlyActive = true,
        CancellationToken cancellationToken = default);

    Task<Result<Unit4ProductObjectDto>> GetProductByIdAsync(
        string productId,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<Unit4StockLevelDto>>> GetStockLevelsAsync(
        string? warehouse = null,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<Unit4PurchasePriceDto>>> GetPurchasePricesAsync(
        string? productId = null,
        string? supplierId = null,
        int maxPages = 1,
        CancellationToken cancellationToken = default);
}
