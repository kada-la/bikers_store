using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Domain.Common;

namespace InventoryManagementSystem.Application.Interfaces;

/// <summary>
/// Typed HTTP client for Unit4 Business World Purchase Orders and Requisitions.
/// </summary>
public interface IUnit4PurchasingClient
{
    Task<Result<IReadOnlyList<Unit4PurchaseOrderDto>>> GetPurchaseOrdersAsync(
        int offset = 0,
        int limit = 25,
        string? orderBy = "orderNumber desc",
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<Unit4PurchaseOrderQueryDto>>> GetStorePurchaseOrderLinesAsync(
        string warehouse = "STORE1",
        int offset = 0,
        int limit = 50,
        CancellationToken cancellationToken = default);

    Task<Result<Unit4PurchaseOrderDto>> GetPurchaseOrderByNumberAsync(
        long orderNumber,
        CancellationToken cancellationToken = default);

    Task<Result<Unit4PurchaseOrderDto>> CreatePurchaseOrderAsync(
        Unit4PurchaseOrderDto dto,
        CancellationToken cancellationToken = default);

    Task<Result> CancelPurchaseOrderAsync(
        long orderNumber,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<Unit4RequisitionObjectDto>>> GetRecentRequisitionsAsync(
        long minOrderNumber = 18022650,
        int limit = 20,
        CancellationToken cancellationToken = default);

    Task<Result<Unit4RequisitionCreateDto>> CreateRequisitionAsync(
        Unit4RequisitionCreateDto dto,
        CancellationToken cancellationToken = default);
}
