using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Domain.Common;

namespace InventoryManagementSystem.Application.Interfaces;

public interface IPurchaseOrderService
{
    Task<IReadOnlyList<PurchaseOrderListDto>> GetAllAsync(
        string? searchTerm = null,
        string? status = null,
        string? supplierId = null,
        string? warehouseCode = null);

    Task<PurchaseOrderDetailsDto?> GetByOrderNumberAsync(long orderNumber);

    Task<PurchaseOrderCreateDto> GetCreateFormContextAsync(
        string? supplierId = null,
        IEnumerable<string>? productIds = null);

    Task<IReadOnlyList<ReplenishmentSuggestionDto>> GetReplenishmentSuggestionsAsync(
        string? warehouseCode = "STORE1",
        string? supplierId = null);

    Task<Result<long>> CreateAsync(
        PurchaseOrderCreateDto model,
        CancellationToken cancellationToken = default);

    Task<Result<PurchaseOrderSyncSummaryDto>> SyncPurchaseOrdersFromErpAsync(
        string? warehouseFilter = "STORE1",
        int limit = 15,
        CancellationToken cancellationToken = default);

    Task<Result<PurchaseOrderDetailsDto>> SyncSinglePurchaseOrderFromErpAsync(
        long orderNumber,
        CancellationToken cancellationToken = default);

    Task<Result> CancelOrderAsync(
        long orderNumber,
        bool syncToErp = true,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<RequisitionSummaryDto>>> GetRecentRequisitionsFromErpAsync(
        long minOrderNumber = 18022650,
        int limit = 20,
        CancellationToken cancellationToken = default);
}
