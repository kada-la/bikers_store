using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Application.Interfaces;
using InventoryManagementSystem.Domain.Common;
using InventoryManagementSystem.Domain.Entities;

namespace InventoryManagementSystem.Application.Services;

/// <summary>
/// Manages local &amp; Unit4 ERP purchase orders, low-stock replenishment suggestions, and recent requisitions.
/// </summary>
public sealed class PurchaseOrderService : IPurchaseOrderService
{
    private const string DefaultFallbackCategoryId = "UNASSIGNED";
    private const string DefaultFallbackSupplierId = "UNKNOWN";

    private readonly IUnitOfWork _unitOfWork;
    private readonly IUnit4PurchasingClient _purchasingClient;
    private readonly IUnit4SupplierClient _supplierClient;
    private readonly IUnit4CatalogClient _catalogClient;

    public PurchaseOrderService(
        IUnitOfWork unitOfWork,
        IUnit4PurchasingClient purchasingClient,
        IUnit4SupplierClient supplierClient,
        IUnit4CatalogClient catalogClient)
    {
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _purchasingClient = purchasingClient ?? throw new ArgumentNullException(nameof(purchasingClient));
        _supplierClient = supplierClient ?? throw new ArgumentNullException(nameof(supplierClient));
        _catalogClient = catalogClient ?? throw new ArgumentNullException(nameof(catalogClient));
    }

    public async Task<IReadOnlyList<PurchaseOrderListDto>> GetAllAsync(
        string? searchTerm = null,
        string? status = null,
        string? supplierId = null,
        string? warehouseCode = null)
    {
        var orders = await _unitOfWork.PurchaseOrders.GetAllWithDetailsAsync(searchTerm, status, supplierId, warehouseCode);
        return orders.Select(po => new PurchaseOrderListDto
        {
            OrderNumber = po.OrderNumber,
            CompanyId = po.CompanyId,
            SupplierId = po.SupplierId,
            SupplierName = po.Supplier?.SupplierName ?? po.SupplierId,
            OrderDate = po.OrderDate,
            DeliveryDate = po.DeliveryDate,
            OrderStatus = po.OrderStatus,
            CurrencyCode = po.CurrencyCode,
            TotalCurrencyAmount = po.TotalCurrencyAmount,
            WarehouseCode = po.WarehouseCode,
            RequestedBy = po.RequestedBy,
            Responsible = po.Responsible,
            LineCount = po.Lines.Count,
            TotalOrderedUnits = po.Lines.Sum(l => l.Quantity),
            TotalDeliveredUnits = po.Lines.Sum(l => l.DeliveredQuantity),
            IsSyncedToErp = po.IsSyncedToErp,
            ErpSyncStatus = po.ErpSyncStatus,
            LastSyncedAtUtc = po.LastSyncedAtUtc
        }).ToList();
    }

    public async Task<PurchaseOrderDetailsDto?> GetByOrderNumberAsync(long orderNumber)
    {
        var po = await _unitOfWork.PurchaseOrders.GetWithLinesByOrderNumberAsync(orderNumber);
        return po == null ? null : MapDetailsDto(po);
    }

    public async Task<PurchaseOrderCreateDto> GetCreateFormContextAsync(
        string? supplierId = null,
        IEnumerable<string>? productIds = null)
    {
        var suppliersTask = _unitOfWork.Suppliers.GetAllAsync();
        var productsTask = _unitOfWork.Products.GetAllWithCategoryAsync(includeInactive: false);
        await Task.WhenAll(suppliersTask, productsTask);

        var suppliers = suppliersTask.Result
            .Where(s => s.IsActive)
            .OrderBy(s => s.SupplierName)
            .Select(s => new SupplierLookupDto(s.SupplierId, s.SupplierName, s.City, s.IsActive))
            .ToList();

        var activeProducts = productsTask.Result
            .OrderBy(p => p.ProductName)
            .ToList();

        var productLookups = activeProducts
            .Select(p => new ProductLookupDto(
                p.ProductId,
                p.ProductName,
                p.Price,
                p.StockQuantity,
                p.Category?.CategoryName ?? string.Empty,
                p.Supplier?.SupplierName,
                p.UnitOfMeasure,
                p.WarehouseCode))
            .ToList();

        var model = new PurchaseOrderCreateDto
        {
            SupplierId = supplierId?.Trim() ?? string.Empty,
            AvailableSuppliers = suppliers,
            AvailableProducts = productLookups
        };

        var requestedIds = productIds?
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (requestedIds != null && requestedIds.Count > 0)
        {
            foreach (var prod in activeProducts.Where(p => requestedIds.Contains(p.ProductId)))
            {
                var available = Math.Max(0, prod.StockQuantity - prod.ReservedQuantity);
                var qty = Math.Max(1, prod.TargetStockLevel - available);

                model.Lines.Add(new PurchaseOrderLineCreateDto
                {
                    ProductId = prod.ProductId,
                    ProductDescription = prod.ProductName,
                    Quantity = qty,
                    UnitPrice = prod.Price,
                    UnitOfMeasure = string.IsNullOrWhiteSpace(prod.UnitOfMeasure) ? "UN" : prod.UnitOfMeasure,
                    WarehouseCode = string.IsNullOrWhiteSpace(prod.WarehouseCode) ? "STORE1" : prod.WarehouseCode,
                    AccountCode = "41000",
                    DeliveryDate = model.DeliveryDate
                });

                if (string.IsNullOrWhiteSpace(model.SupplierId) && !string.IsNullOrWhiteSpace(prod.SupplierId))
                {
                    model.SupplierId = prod.SupplierId;
                }
            }
        }

        if (model.Lines.Count == 0)
        {
            model.Lines.Add(new PurchaseOrderLineCreateDto
            {
                Quantity = 10,
                UnitOfMeasure = "UN",
                WarehouseCode = "STORE1",
                AccountCode = "41000",
                DeliveryDate = model.DeliveryDate
            });
        }

        return model;
    }

    public async Task<IReadOnlyList<ReplenishmentSuggestionDto>> GetReplenishmentSuggestionsAsync(
        string? warehouseCode = "STORE1",
        string? supplierId = null)
    {
        var products = await _unitOfWork.Products.GetAllWithCategoryAsync(includeInactive: false);
        var whFilter = warehouseCode?.Trim();
        var supFilter = supplierId?.Trim();

        return products
            .Where(p => p.IsStocked)
            .Where(p => string.IsNullOrWhiteSpace(whFilter) ||
                        string.Equals(p.WarehouseCode?.Trim(), whFilter, StringComparison.OrdinalIgnoreCase))
            .Where(p => string.IsNullOrWhiteSpace(supFilter) ||
                        string.Equals(p.SupplierId?.Trim(), supFilter, StringComparison.OrdinalIgnoreCase))
            .Select(p =>
            {
                var available = Math.Max(0, p.StockQuantity - p.ReservedQuantity);
                var recommended = Math.Max(1, p.TargetStockLevel - available);
                return new ReplenishmentSuggestionDto
                {
                    ProductId = p.ProductId,
                    ProductName = p.ProductName,
                    CategoryName = p.Category?.CategoryName ?? p.CategoryId,
                    SupplierId = p.SupplierId,
                    SupplierName = p.Supplier?.SupplierName ?? p.SupplierId,
                    WarehouseCode = string.IsNullOrWhiteSpace(p.WarehouseCode) ? "STORE1" : p.WarehouseCode!,
                    UnitOfMeasure = string.IsNullOrWhiteSpace(p.UnitOfMeasure) ? "UN" : p.UnitOfMeasure!,
                    StockQuantity = p.StockQuantity,
                    ReservedQuantity = p.ReservedQuantity,
                    AvailableQuantity = available,
                    ReorderLevel = p.ReorderLevel,
                    TargetStockLevel = p.TargetStockLevel,
                    RecommendedQuantity = recommended,
                    EstimatedUnitPrice = p.Price
                };
            })
            .Where(s => s.AvailableQuantity <= s.ReorderLevel)
            .OrderByDescending(s => s.AvailableQuantity <= 0)
            .ThenByDescending(s => s.ReorderLevel - s.AvailableQuantity)
            .ThenBy(s => s.ProductName)
            .ToList();
    }

    public async Task<Result<long>> CreateAsync(
        PurchaseOrderCreateDto model,
        CancellationToken cancellationToken = default)
    {
        if (model == null)
            return Result.Failure<long>("Purchase order data is required.");

        var supplierId = model.SupplierId?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(supplierId) || !await _unitOfWork.Suppliers.ExistsAsync(supplierId))
            return Result.Failure<long>("Please select a valid supplier.");

        var validInputLines = model.Lines?
            .Where(l => !string.IsNullOrWhiteSpace(l.ProductId) && l.Quantity > 0)
            .ToList() ?? new List<PurchaseOrderLineCreateDto>();

        if (validInputLines.Count == 0)
            return Result.Failure<long>("At least one valid product line item with quantity greater than zero is required.");

        var existingProducts = (await _unitOfWork.Products.FindAsync(_ => true))
            .ToDictionary(p => p.ProductId, StringComparer.OrdinalIgnoreCase);

        foreach (var line in validInputLines)
        {
            if (!existingProducts.ContainsKey(line.ProductId.Trim()))
            {
                return Result.Failure<long>($"Product '{line.ProductId}' does not exist in local inventory.");
            }
        }

        var now = DateTime.UtcNow;
        var deliveryDate = model.DeliveryDate ?? model.OrderDate.AddDays(7);
        var warehouse = string.IsNullOrWhiteSpace(model.WarehouseCode) ? "STORE1" : Truncate(model.WarehouseCode.Trim().ToUpperInvariant(), 50);
        var currency = string.IsNullOrWhiteSpace(model.CurrencyCode) ? "KES" : Truncate(model.CurrencyCode.Trim().ToUpperInvariant(), 10);

        var orderLines = new List<PurchaseOrderLine>();
        var totalAmount = 0m;
        var lineIndex = 1;

        foreach (var item in validInputLines)
        {
            var prod = existingProducts[item.ProductId.Trim()];
            var unitPrice = item.UnitPrice >= 0 ? item.UnitPrice : prod.Price;
            var lineAmount = Math.Round(item.Quantity * unitPrice, 2, MidpointRounding.AwayFromZero);
            totalAmount += lineAmount;

            var lineWh = string.IsNullOrWhiteSpace(item.WarehouseCode) ? warehouse : Truncate(item.WarehouseCode.Trim().ToUpperInvariant(), 50);
            var lineUom = string.IsNullOrWhiteSpace(item.UnitOfMeasure)
                ? (string.IsNullOrWhiteSpace(prod.UnitOfMeasure) ? "UN" : prod.UnitOfMeasure!)
                : Truncate(item.UnitOfMeasure.Trim().ToUpperInvariant(), 20);

            orderLines.Add(new PurchaseOrderLine
            {
                LineNumber = lineIndex++,
                ProductId = prod.ProductId,
                ProductDescription = Truncate(string.IsNullOrWhiteSpace(item.ProductDescription) ? prod.ProductName : item.ProductDescription.Trim(), 200),
                ProductText = TruncateOrNull(item.ProductText, 500),
                WarehouseCode = lineWh,
                UnitOfMeasure = lineUom,
                Quantity = item.Quantity,
                DeliveredQuantity = 0m,
                UnitPrice = unitPrice,
                CurrencyAmount = lineAmount,
                AccountCode = string.IsNullOrWhiteSpace(item.AccountCode) ? "41000" : Truncate(item.AccountCode.Trim(), 50),
                TaxCode = "0",
                LineStatus = "O",
                DeliveryDate = item.DeliveryDate ?? deliveryDate
            });
        }

        var orderNumber = await _unitOfWork.PurchaseOrders.GetNextLocalOrderNumberAsync();
        var isSyncedToErp = false;
        var erpSyncStatus = model.SubmitToErp ? "Pending" : "LocalOnly";
        var erpSyncMessage = model.SubmitToErp ? null : "Saved locally without Unit4 ERP submission.";

        if (model.SubmitToErp)
        {
            var unit4Payload = BuildUnit4CreatePayload(model, supplierId, currency, warehouse, deliveryDate, orderLines);
            var erpResult = await _purchasingClient.CreatePurchaseOrderAsync(unit4Payload, cancellationToken);
            if (erpResult.IsSuccess && erpResult.Value != null)
            {
                if (erpResult.Value.OrderNumber > 0)
                {
                    orderNumber = erpResult.Value.OrderNumber;
                }
                isSyncedToErp = true;
                erpSyncStatus = "Synced";
                erpSyncMessage = $"Submitted to Unit4 ERP (Order #{orderNumber}).";
            }
            else
            {
                isSyncedToErp = false;
                erpSyncStatus = "LocalFallback";
                erpSyncMessage = TruncateOrNull($"Saved locally (#{orderNumber}). Unit4 ERP validation response: {erpResult.ErrorMessage}", 500);
            }
        }

        foreach (var line in orderLines)
        {
            line.OrderNumber = orderNumber;
        }

        var order = new PurchaseOrder
        {
            OrderNumber = orderNumber,
            CompanyId = "GG",
            SupplierId = supplierId,
            OrderDate = model.OrderDate,
            DeliveryDate = deliveryDate,
            OrderStatus = "O",
            OrderType = "10",
            CurrencyCode = currency,
            ExchangeRate = 1.0m,
            PaymentTermsId = TruncateOrNull(model.PaymentTermsId, 20) ?? "30",
            PaymentMethod = TruncateOrNull(model.PaymentMethod, 20) ?? "IE",
            WarehouseCode = warehouse,
            RequestedBy = TruncateOrNull(model.RequestedBy, 100),
            ExternalReference = TruncateOrNull(model.ExternalReference, 200),
            HeaderText = TruncateOrNull(model.HeaderText, 500),
            DeliveryAddress = TruncateOrNull(model.DeliveryAddress, 500),
            TotalCurrencyAmount = Math.Round(totalAmount, 2, MidpointRounding.AwayFromZero),
            IsSyncedToErp = isSyncedToErp,
            ErpSyncStatus = erpSyncStatus,
            ErpSyncMessage = erpSyncMessage,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            LastSyncedAtUtc = isSyncedToErp ? now : null,
            Lines = orderLines
        };

        await _unitOfWork.PurchaseOrders.AddAsync(order);
        await _unitOfWork.CompleteAsync(cancellationToken);

        return Result.Success(order.OrderNumber);
    }

    public async Task<Result<PurchaseOrderSyncSummaryDto>> SyncPurchaseOrdersFromErpAsync(
        string? warehouseFilter = "STORE1",
        int limit = 15,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var clampedLimit = Math.Clamp(limit, 1, 30);
            var hydratedOrders = new Dictionary<long, Unit4PurchaseOrderDto>();
            var targetOrderNumbers = new List<long>();

            if (!string.IsNullOrWhiteSpace(warehouseFilter))
            {
                var lineQueryRes = await _purchasingClient.GetStorePurchaseOrderLinesAsync(
                    warehouseFilter.Trim(),
                    offset: 0,
                    limit: Math.Max(clampedLimit * 5, 50),
                    cancellationToken: cancellationToken);

                if (lineQueryRes.IsFailure)
                {
                    return Result<PurchaseOrderSyncSummaryDto>.Failure(
                        lineQueryRes.ErrorMessage ?? "Failed to query Unit4 warehouse purchase orders.",
                        lineQueryRes.ErrorCode);
                }

                targetOrderNumbers = lineQueryRes.Value!
                    .Select(l => l.OrderNumber)
                    .Where(n => n > 0)
                    .Distinct()
                    .OrderByDescending(n => n)
                    .Take(clampedLimit)
                    .ToList();
            }

            if (targetOrderNumbers.Count == 0)
            {
                var objectsRes = await _purchasingClient.GetPurchaseOrdersAsync(0, clampedLimit, "orderNumber desc", cancellationToken);
                if (objectsRes.IsFailure)
                {
                    return Result<PurchaseOrderSyncSummaryDto>.Failure(
                        objectsRes.ErrorMessage ?? "Failed to retrieve purchase orders from Unit4 ERP.",
                        objectsRes.ErrorCode);
                }

                foreach (var obj in objectsRes.Value!.Where(o => o.OrderNumber > 0))
                {
                    hydratedOrders[obj.OrderNumber] = obj;
                    if (!targetOrderNumbers.Contains(obj.OrderNumber))
                    {
                        targetOrderNumbers.Add(obj.OrderNumber);
                    }
                }
            }
            else
            {
                // Hydrate complete PO DTOs concurrently in bounded batch (verified < 15 orders)
                var fetchTasks = targetOrderNumbers
                    .Select(async orderNo => new { OrderNo = orderNo, Result = await _purchasingClient.GetPurchaseOrderByNumberAsync(orderNo, cancellationToken) })
                    .ToList();

                var results = await Task.WhenAll(fetchTasks);
                foreach (var entry in results)
                {
                    if (entry.Result.IsSuccess && entry.Result.Value != null)
                    {
                        hydratedOrders[entry.OrderNo] = entry.Result.Value;
                    }
                }
            }

            if (hydratedOrders.Count == 0)
            {
                return Result.Success(new PurchaseOrderSyncSummaryDto
                {
                    SyncedAtUtc = DateTime.UtcNow,
                    Message = $"No matching Unit4 purchase orders found for filter '{warehouseFilter ?? "ALL"}'."
                });
            }

            var summary = await UpsertUnit4PurchaseOrdersAsync(hydratedOrders.Values.ToList(), cancellationToken);
            return Result.Success(summary);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return Result<PurchaseOrderSyncSummaryDto>.Failure($"Purchase order sync failed: {ex.InnerException?.Message ?? ex.Message}");
        }
    }

    public async Task<Result<PurchaseOrderDetailsDto>> SyncSinglePurchaseOrderFromErpAsync(
        long orderNumber,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (orderNumber <= 0)
                return Result.Failure<PurchaseOrderDetailsDto>("Valid Purchase Order number is required.");

            var erpRes = await _purchasingClient.GetPurchaseOrderByNumberAsync(orderNumber, cancellationToken);
            if (erpRes.IsFailure || erpRes.Value == null)
            {
                return Result<PurchaseOrderDetailsDto>.Failure(
                    erpRes.ErrorMessage ?? $"Purchase Order #{orderNumber} was not found in Unit4 ERP.",
                    erpRes.ErrorCode);
            }

            await UpsertUnit4PurchaseOrdersAsync(new[] { erpRes.Value }, cancellationToken);

            var details = await GetByOrderNumberAsync(orderNumber);
            return details != null
                ? Result.Success(details)
                : Result.Failure<PurchaseOrderDetailsDto>($"Purchase Order #{orderNumber} synced but could not be reloaded.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return Result<PurchaseOrderDetailsDto>.Failure($"Failed to sync Purchase Order #{orderNumber}: {ex.InnerException?.Message ?? ex.Message}");
        }
    }

    public async Task<Result> CancelOrderAsync(
        long orderNumber,
        bool syncToErp = true,
        CancellationToken cancellationToken = default)
    {
        var order = await _unitOfWork.PurchaseOrders.GetWithLinesByOrderNumberAsync(orderNumber);
        if (order == null)
            return Result.Failure($"Purchase Order #{orderNumber} was not found.");

        if (string.Equals(order.OrderStatus, "C", StringComparison.OrdinalIgnoreCase))
            return Result.Failure($"Purchase Order #{orderNumber} is already cancelled.");

        if (syncToErp && order.IsSyncedToErp && orderNumber < 90_000_000)
        {
            var erpCancel = await _purchasingClient.CancelPurchaseOrderAsync(orderNumber, cancellationToken);
            if (erpCancel.IsFailure)
            {
                return Result.Failure($"Unit4 ERP cancel failed: {erpCancel.ErrorMessage}");
            }
        }

        order.OrderStatus = "C";
        order.UpdatedAtUtc = DateTime.UtcNow;
        foreach (var line in order.Lines)
        {
            line.LineStatus = "C";
        }

        _unitOfWork.PurchaseOrders.Update(order);
        await _unitOfWork.CompleteAsync(cancellationToken);

        return Result.Success();
    }

    public async Task<Result<IReadOnlyList<RequisitionSummaryDto>>> GetRecentRequisitionsFromErpAsync(
        long minOrderNumber = 18022650,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var res = await _purchasingClient.GetRecentRequisitionsAsync(minOrderNumber, limit, cancellationToken);
        if (res.IsFailure)
        {
            return Result<IReadOnlyList<RequisitionSummaryDto>>.Failure(
                res.ErrorMessage ?? "Failed to query live Unit4 requisitions.",
                res.ErrorCode);
        }

        var list = res.Value!.Select(r =>
        {
            var lines = (r.RequisitionLineInformation ?? new List<Unit4RequisitionLineObjectDto>())
                .Select(l => new RequisitionLineSummaryDto
                {
                    OrderLineNumber = l.OrderLineNumber,
                    ProductId = l.ProductId?.Trim(),
                    ProductDescription = l.ProductDescription?.Trim(),
                    SupplierId = l.SupplierId?.Trim(),
                    Quantity = l.Quantity,
                    Unit = string.IsNullOrWhiteSpace(l.Unit) ? "UN" : l.Unit.Trim(),
                    UnitPrice = l.UnitPrice,
                    CurrencyAmount = l.CurrencyAmount,
                    CurrencyCode = string.IsNullOrWhiteSpace(l.CurrencyCode) ? "KES" : l.CurrencyCode.Trim(),
                    PurchaseOrder = l.PurchaseOrder > 0 ? l.PurchaseOrder : null,
                    LineStatus = l.LineStatus?.Trim(),
                    WorkflowState = l.WorkflowState?.Trim(),
                    Warehouse = l.Warehouse?.Trim()
                })
                .ToList();

            return new RequisitionSummaryDto
            {
                OrderNumber = r.OrderNumber,
                CompanyId = string.IsNullOrWhiteSpace(r.CompanyId) ? "GG" : r.CompanyId.Trim(),
                RequestedBy = r.RequestedBy?.Trim(),
                RequisitionerId = r.RequisitionerId?.Trim(),
                RequisitionName = r.RequisitionName?.Trim(),
                LineCount = lines.Count,
                TotalCurrencyAmount = lines.Sum(x => x.CurrencyAmount),
                CurrencyCode = lines.Select(x => x.CurrencyCode).FirstOrDefault(c => !string.IsNullOrWhiteSpace(c)) ?? "KES",
                LinkedPurchaseOrder = lines.Select(x => x.PurchaseOrder).FirstOrDefault(po => po.HasValue),
                Lines = lines
            };
        }).ToList();

        return Result.Success<IReadOnlyList<RequisitionSummaryDto>>(list);
    }

    private async Task<PurchaseOrderSyncSummaryDto> UpsertUnit4PurchaseOrdersAsync(
        IReadOnlyList<Unit4PurchaseOrderDto> erpOrders,
        CancellationToken cancellationToken)
    {
        var summary = new PurchaseOrderSyncSummaryDto();
        var now = DateTime.UtcNow;

        // 1. Preload categories, suppliers, and products flat (without Include graphs)
        var existingCategories = await _unitOfWork.Categories.FindAsync(_ => true);
        var categoryIds = new HashSet<string>(existingCategories.Select(c => c.CategoryId), StringComparer.OrdinalIgnoreCase);

        if (!categoryIds.Contains(DefaultFallbackCategoryId))
        {
            await _unitOfWork.Categories.AddAsync(new Category
            {
                CategoryId = DefaultFallbackCategoryId,
                CategoryName = "Unassigned Category",
                IsActive = true,
                LastSyncedAtUtc = now
            });
            categoryIds.Add(DefaultFallbackCategoryId);
            await _unitOfWork.CompleteAsync(cancellationToken);
        }

        // Ensure product groups referenced on PO lines exist locally
        var lineGroups = erpOrders
            .SelectMany(o => o.OrderLineInformation ?? Enumerable.Empty<Unit4OrderLineDto>())
            .Select(l => l.ProductGroup?.Trim())
            .Where(g => !string.IsNullOrWhiteSpace(g))
            .Select(g => Truncate(g!, 50))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var createdCategories = false;
        foreach (var groupCode in lineGroups)
        {
            if (!categoryIds.Contains(groupCode))
            {
                await _unitOfWork.Categories.AddAsync(new Category
                {
                    CategoryId = groupCode,
                    CategoryName = groupCode,
                    IsActive = true,
                    LastSyncedAtUtc = now
                });
                categoryIds.Add(groupCode);
                createdCategories = true;
            }
        }
        if (createdCategories)
        {
            await _unitOfWork.CompleteAsync(cancellationToken);
        }

        // 2. Ensure all referenced Suppliers exist before saving Purchase Orders
        var existingSuppliers = await _unitOfWork.Suppliers.GetAllAsync();
        var supplierIds = new HashSet<string>(existingSuppliers.Select(s => s.SupplierId), StringComparer.OrdinalIgnoreCase);

        var referencedSupplierIds = erpOrders
            .Select(o => o.ResolveSupplierId())
            .Concat(erpOrders.SelectMany(o => o.OrderLineInformation ?? Enumerable.Empty<Unit4OrderLineDto>()).Select(l => l.SupplierId?.Trim()))
            .Select(s => string.IsNullOrWhiteSpace(s) ? DefaultFallbackSupplierId : Truncate(s!, 50))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var supCode in referencedSupplierIds)
        {
            if (!supplierIds.Contains(supCode))
            {
                await EnsureSupplierExistsAsync(supCode, supplierIds, now, cancellationToken);
                summary.SuppliersAutoCreated++;
            }
        }
        if (summary.SuppliersAutoCreated > 0)
        {
            await _unitOfWork.CompleteAsync(cancellationToken);
        }

        // 3. Ensure all referenced Products exist before saving Purchase Order Lines
        var existingProducts = await _unitOfWork.Products.FindAsync(_ => true);
        var productIds = new HashSet<string>(existingProducts.Select(p => p.ProductId), StringComparer.OrdinalIgnoreCase);

        var missingLineProducts = erpOrders
            .SelectMany(o => o.OrderLineInformation ?? Enumerable.Empty<Unit4OrderLineDto>())
            .Where(l => !string.IsNullOrWhiteSpace(l.ProductId))
            .GroupBy(l => Truncate(l.ProductId!.Trim(), 50), StringComparer.OrdinalIgnoreCase)
            .Where(g => !productIds.Contains(g.Key))
            .ToList();

        foreach (var grp in missingLineProducts)
        {
            var prodCode = grp.Key;
            var sampleLine = grp.First();
            var catCode = string.IsNullOrWhiteSpace(sampleLine.ProductGroup)
                ? DefaultFallbackCategoryId
                : Truncate(sampleLine.ProductGroup.Trim(), 50);

            if (!categoryIds.Contains(catCode)) catCode = DefaultFallbackCategoryId;

            var supCode = !string.IsNullOrWhiteSpace(sampleLine.SupplierId) && supplierIds.Contains(Truncate(sampleLine.SupplierId.Trim(), 50))
                ? Truncate(sampleLine.SupplierId.Trim(), 50)
                : null;

            var isStocked = string.Equals(sampleLine.Warehouse?.Trim(), "STORE1", StringComparison.OrdinalIgnoreCase) ||
                            prodCode.StartsWith("ST", StringComparison.OrdinalIgnoreCase);

            await _unitOfWork.Products.AddAsync(new Product
            {
                ProductId = prodCode,
                ProductName = Truncate(string.IsNullOrWhiteSpace(sampleLine.ProductDescription) ? prodCode : sampleLine.ProductDescription.Trim(), 200),
                CategoryId = catCode,
                SupplierId = supCode,
                Description = "Auto-provisioned during Unit4 Purchase Order sync",
                Price = Math.Clamp(sampleLine.UnitPrice, 0m, 99_999_999.99m),
                StockQuantity = 0,
                ReservedQuantity = 0,
                UnitOfMeasure = string.IsNullOrWhiteSpace(sampleLine.Unit) ? "UN" : Truncate(sampleLine.Unit.Trim().ToUpperInvariant(), 20),
                WarehouseCode = TruncateOrNull(sampleLine.Warehouse?.ToUpperInvariant(), 50),
                IsStocked = isStocked,
                ReorderLevel = 10,
                TargetStockLevel = 50,
                IsActive = true,
                LastSyncedAtUtc = now
            });
            productIds.Add(prodCode);
            summary.ProductsAutoCreated++;
        }
        if (summary.ProductsAutoCreated > 0)
        {
            await _unitOfWork.CompleteAsync(cancellationToken);
        }

        // 4. Upsert PurchaseOrders & deduplicated PurchaseOrderLines
        foreach (var erp in erpOrders.Where(o => o.OrderNumber > 0))
        {
            var supplierCode = erp.ResolveSupplierId();
            supplierCode = string.IsNullOrWhiteSpace(supplierCode) ? DefaultFallbackSupplierId : Truncate(supplierCode, 50);

            var orderDate = ParseUnit4Date(erp.OrderDate) ?? now.Date;
            var deliveryDate = ParseUnit4Date(erp.OrderDeliveryInformation?.DeliveryDate);
            var rawLines = (erp.OrderLineInformation ?? new List<Unit4OrderLineDto>())
                .Where(l => !string.IsNullOrWhiteSpace(l.ProductId) && productIds.Contains(Truncate(l.ProductId!.Trim(), 50)))
                .OrderBy(l => l.LineNumber)
                .ToList();

            // Deduplicate by explicit LineNumber and safely number any lines lacking one to honor IX_PurchaseOrderLines_OrderNumber_LineNumber
            var nextFallbackLineNo = rawLines.Where(l => l.LineNumber > 0).Select(l => l.LineNumber).DefaultIfEmpty(0).Max() + 1;
            var normalizedLines = rawLines
                .GroupBy(l => l.LineNumber > 0 ? l.LineNumber : 0)
                .SelectMany(g => g.Key > 0 ? g.Take(1) : (IEnumerable<Unit4OrderLineDto>)g)
                .Select(l =>
                {
                    var lineNum = l.LineNumber > 0 ? l.LineNumber : nextFallbackLineNo++;
                    return new PurchaseOrderLine
                    {
                        OrderNumber = erp.OrderNumber,
                        LineNumber = lineNum,
                        ProductId = Truncate(l.ProductId!.Trim(), 50),
                        ProductDescription = Truncate(string.IsNullOrWhiteSpace(l.ProductDescription) ? l.ProductId!.Trim() : l.ProductDescription.Trim(), 200),
                        ProductText = TruncateOrNull(l.ProductText, 500),
                        WarehouseCode = TruncateOrNull(l.Warehouse?.ToUpperInvariant(), 50),
                        UnitOfMeasure = string.IsNullOrWhiteSpace(l.Unit) ? "UN" : Truncate(l.Unit.Trim().ToUpperInvariant(), 20),
                        Quantity = Math.Max(0m, l.Quantity),
                        DeliveredQuantity = Math.Max(0m, l.DeliveredNumber ?? 0m),
                        UnitPrice = Math.Max(0m, l.UnitPrice),
                        CurrencyAmount = Math.Max(0m, l.CurrencyAmount),
                        AccountCode = TruncateOrNull(l.Account, 50),
                        TaxCode = TruncateOrNull(l.TaxCode, 20),
                        LineStatus = string.IsNullOrWhiteSpace(l.LineStatus) ? "O" : Truncate(l.LineStatus.Trim(), 10),
                        DeliveryDate = ParseUnit4Date(l.LineDeliveryDate) ?? ParseUnit4Date(l.DeliveryDate),
                        RequisitionNumber = l.Requisition is > 0 ? l.Requisition : null
                    };
                })
                .GroupBy(l => l.LineNumber)
                .Select(g => g.First())
                .ToList();

            var headerWh = normalizedLines.Select(l => l.WarehouseCode).FirstOrDefault(w => !string.IsNullOrWhiteSpace(w));
            var headerReq = normalizedLines.Select(l => l.RequisitionNumber).FirstOrDefault(r => r.HasValue);
            var totalCurrencyAmt = Math.Round(normalizedLines.Sum(l => l.CurrencyAmount), 2, MidpointRounding.AwayFromZero);

            var existingPo = await _unitOfWork.PurchaseOrders.GetWithLinesByOrderNumberAsync(erp.OrderNumber);
            if (existingPo != null)
            {
                existingPo.CompanyId = string.IsNullOrWhiteSpace(erp.CompanyId) ? "GG" : Truncate(erp.CompanyId.Trim(), 20);
                existingPo.SupplierId = supplierCode;
                existingPo.OrderDate = orderDate;
                existingPo.DeliveryDate = deliveryDate;
                existingPo.OrderStatus = string.IsNullOrWhiteSpace(erp.OrderStatus) ? "O" : Truncate(erp.OrderStatus.Trim(), 10);
                existingPo.OrderType = string.IsNullOrWhiteSpace(erp.OrderType) ? "10" : Truncate(erp.OrderType.Trim(), 10);
                existingPo.CurrencyCode = string.IsNullOrWhiteSpace(erp.CurrencyCode) ? "KES" : Truncate(erp.CurrencyCode.Trim(), 10);
                existingPo.ExchangeRate = erp.ResolveExchangeRate();
                existingPo.PaymentTermsId = TruncateOrNull(erp.PaymentTermsId, 20);
                existingPo.PaymentMethod = TruncateOrNull(erp.PaymentMethod, 20);
                existingPo.WarehouseCode = headerWh;
                existingPo.RequestedBy = TruncateOrNull(erp.RequestedBy, 100);
                existingPo.Responsible = TruncateOrNull(erp.Responsible, 100);
                existingPo.ExternalReference = TruncateOrNull(erp.ExternalReference, 200);
                existingPo.HeaderText = TruncateOrNull(erp.HeaderText, 500);
                existingPo.DeliveryAddress = TruncateOrNull(
                    string.IsNullOrWhiteSpace(erp.OrderDeliveryInformation?.ManualDeliveryAddress)
                        ? erp.OrderDeliveryInformation?.DeliveryAddress
                        : erp.OrderDeliveryInformation!.ManualDeliveryAddress,
                    500);
                existingPo.TotalCurrencyAmount = totalCurrencyAmt;
                existingPo.RequisitionNumber = headerReq;
                existingPo.IsSyncedToErp = true;
                existingPo.ErpSyncStatus = "Synced";
                existingPo.ErpSyncMessage = "Synchronized from Unit4 ERP";
                existingPo.UpdatedAtUtc = now;
                existingPo.LastSyncedAtUtc = now;

                // Replace lines cleanly via tracked collection
                existingPo.Lines.Clear();
                foreach (var line in normalizedLines)
                {
                    existingPo.Lines.Add(line);
                }

                _unitOfWork.PurchaseOrders.Update(existingPo);
                summary.OrdersUpdated++;
            }
            else
            {
                var newPo = new PurchaseOrder
                {
                    OrderNumber = erp.OrderNumber,
                    CompanyId = string.IsNullOrWhiteSpace(erp.CompanyId) ? "GG" : Truncate(erp.CompanyId.Trim(), 20),
                    SupplierId = supplierCode,
                    OrderDate = orderDate,
                    DeliveryDate = deliveryDate,
                    OrderStatus = string.IsNullOrWhiteSpace(erp.OrderStatus) ? "O" : Truncate(erp.OrderStatus.Trim(), 10),
                    OrderType = string.IsNullOrWhiteSpace(erp.OrderType) ? "10" : Truncate(erp.OrderType.Trim(), 10),
                    CurrencyCode = string.IsNullOrWhiteSpace(erp.CurrencyCode) ? "KES" : Truncate(erp.CurrencyCode.Trim(), 10),
                    ExchangeRate = erp.ResolveExchangeRate(),
                    PaymentTermsId = TruncateOrNull(erp.PaymentTermsId, 20),
                    PaymentMethod = TruncateOrNull(erp.PaymentMethod, 20),
                    WarehouseCode = headerWh,
                    RequestedBy = TruncateOrNull(erp.RequestedBy, 100),
                    Responsible = TruncateOrNull(erp.Responsible, 100),
                    ExternalReference = TruncateOrNull(erp.ExternalReference, 200),
                    HeaderText = TruncateOrNull(erp.HeaderText, 500),
                    DeliveryAddress = TruncateOrNull(
                        string.IsNullOrWhiteSpace(erp.OrderDeliveryInformation?.ManualDeliveryAddress)
                            ? erp.OrderDeliveryInformation?.DeliveryAddress
                            : erp.OrderDeliveryInformation!.ManualDeliveryAddress,
                        500),
                    TotalCurrencyAmount = totalCurrencyAmt,
                    RequisitionNumber = headerReq,
                    IsSyncedToErp = true,
                    ErpSyncStatus = "Synced",
                    ErpSyncMessage = "Synchronized from Unit4 ERP",
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now,
                    LastSyncedAtUtc = now,
                    Lines = normalizedLines
                };

                await _unitOfWork.PurchaseOrders.AddAsync(newPo);
                summary.OrdersCreated++;
            }

            summary.LinesSynced += normalizedLines.Count;
        }

        await _unitOfWork.CompleteAsync(cancellationToken);

        summary.SyncedAtUtc = now;
        summary.Message = $"Synced {summary.OrdersCreated + summary.OrdersUpdated} purchase orders " +
                          $"({summary.OrdersCreated} new, {summary.OrdersUpdated} updated, {summary.LinesSynced} lines) from Unit4 ERP.";
        return summary;
    }

    private async Task EnsureSupplierExistsAsync(
        string supplierCode,
        HashSet<string> supplierIds,
        DateTime now,
        CancellationToken cancellationToken)
    {
        Supplier entity;
        if (!string.Equals(supplierCode, DefaultFallbackSupplierId, StringComparison.OrdinalIgnoreCase))
        {
            var res = await _supplierClient.GetSupplierAsync(supplierCode, null, cancellationToken);
            if (res.IsSuccess && res.Value != null)
            {
                var s = res.Value;
                entity = new Supplier
                {
                    SupplierId = supplierCode,
                    SupplierName = Truncate(string.IsNullOrWhiteSpace(s.Name) ? supplierCode : s.Name.Trim(), 200),
                    Status = string.IsNullOrWhiteSpace(s.Status) ? "N" : s.Status.Trim()[..1],
                    Email = TruncateOrNull(s.Email, 100),
                    PhoneNumber = TruncateOrNull(s.Telephone, 20),
                    Address = TruncateOrNull(s.Address, 255),
                    City = TruncateOrNull(s.City, 50),
                    PostalCode = TruncateOrNull(s.PostalCode, 20),
                    Country = TruncateOrNull(s.CountryCode, 50),
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now,
                    LastSyncedAtUtc = now
                };
            }
            else
            {
                entity = new Supplier
                {
                    SupplierId = supplierCode,
                    SupplierName = supplierCode,
                    Status = "N",
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now
                };
            }
        }
        else
        {
            entity = new Supplier
            {
                SupplierId = DefaultFallbackSupplierId,
                SupplierName = "Unassigned Vendor",
                Status = "N",
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
        }

        await _unitOfWork.Suppliers.AddAsync(entity);
        supplierIds.Add(supplierCode);
    }

    private static Unit4PurchaseOrderDto BuildUnit4CreatePayload(
        PurchaseOrderCreateDto model,
        string supplierId,
        string currency,
        string warehouse,
        DateTime deliveryDate,
        List<PurchaseOrderLine> lines)
    {
        var delivStr = deliveryDate.ToString("yyyy-MM-ddTHH:mm:ss");
        return new Unit4PurchaseOrderDto
        {
            OrderNumber = 0,
            OrderDate = model.OrderDate.ToString("yyyy-MM-ddTHH:mm:ss"),
            OrderStatus = "O",
            OrderType = "10",
            CurrencyCode = currency,
            PaymentTermsId = string.IsNullOrWhiteSpace(model.PaymentTermsId) ? "30" : model.PaymentTermsId.Trim(),
            PaymentMethod = string.IsNullOrWhiteSpace(model.PaymentMethod) ? "IE" : model.PaymentMethod.Trim(),
            RequestedBy = string.IsNullOrWhiteSpace(model.RequestedBy) ? "PO07" : model.RequestedBy.Trim(),
            SupplierId = supplierId,
            ExternalReference = model.ExternalReference?.Trim(),
            HeaderText = model.HeaderText?.Trim(),
            LedgerType = "P",
            TransactionType = "PO",
            TreatmentCode = "10",
            InvoiceControl = 4,
            OrderBuyerInformation = new Unit4OrderBuyerDto { BuyerCompanyId = "GG" },
            OrderSellerInformation = new Unit4OrderSellerDto { SellerId = supplierId },
            OrderDeliveryInformation = new Unit4OrderDeliveryDto
            {
                DeliveryAddressId = 2530,
                DeliveryDate = delivStr,
                DeliveryDateType = deliveryDate.ToString("yyyyMMdd"),
                DeliveryDateTypeContent = "D",
                DeliveryMethod = "N/A",
                DeliveryTerms = "FOB",
                ManualDeliveryAddress = model.DeliveryAddress?.Trim()
            },
            OrderLineInformation = lines.Select(l =>
            {
                var lineWh = string.IsNullOrWhiteSpace(l.WarehouseCode) ? warehouse : l.WarehouseCode!;
                return new Unit4OrderLineDto
                {
                    LineNumber = l.LineNumber,
                    ProductId = l.ProductId,
                    ProductDescription = l.ProductDescription,
                    ProductText = l.ProductText,
                    Warehouse = lineWh,
                    Unit = l.UnitOfMeasure,
                    Quantity = l.Quantity,
                    UnitPrice = l.UnitPrice,
                    CurrencyAmount = l.CurrencyAmount,
                    CurrencyCode = currency,
                    Account = string.IsNullOrWhiteSpace(l.AccountCode) ? "41000" : l.AccountCode,
                    TaxCode = string.IsNullOrWhiteSpace(l.TaxCode) ? "0" : l.TaxCode,
                    TaxSystem = "I0",
                    LineStatus = "O",
                    PercentageSplit = 100.0m,
                    LineDeliveryDate = (l.DeliveryDate ?? deliveryDate).ToString("yyyy-MM-ddTHH:mm:ss"),
                    DeliveryDate = (l.DeliveryDate ?? deliveryDate).ToString("yyyy-MM-ddTHH:mm:ss"),
                    AttId2 = "DE",
                    LineDimension2 = new Unit4LineDimensionDto { AttributeId = "DE", DimValue = lineWh },
                    AttId5 = "A28",
                    LineDimension5 = new Unit4LineDimensionDto { AttributeId = "A28", DimValue = "ICRAF" },
                    AttId7 = "23",
                    LineDimension7 = new Unit4LineDimensionDto { AttributeId = "23", DimValue = "GBL030" }
                };
            }).ToList()
        };
    }

    private static PurchaseOrderDetailsDto MapDetailsDto(PurchaseOrder po) => new()
    {
        OrderNumber = po.OrderNumber,
        CompanyId = po.CompanyId,
        SupplierId = po.SupplierId,
        SupplierName = po.Supplier?.SupplierName ?? po.SupplierId,
        OrderDate = po.OrderDate,
        DeliveryDate = po.DeliveryDate,
        OrderStatus = po.OrderStatus,
        OrderType = po.OrderType,
        CurrencyCode = po.CurrencyCode,
        ExchangeRate = po.ExchangeRate,
        PaymentTermsId = po.PaymentTermsId,
        PaymentMethod = po.PaymentMethod,
        WarehouseCode = po.WarehouseCode,
        RequestedBy = po.RequestedBy,
        Responsible = po.Responsible,
        ExternalReference = po.ExternalReference,
        HeaderText = po.HeaderText,
        DeliveryAddress = po.DeliveryAddress,
        TotalCurrencyAmount = po.TotalCurrencyAmount,
        RequisitionNumber = po.RequisitionNumber,
        IsSyncedToErp = po.IsSyncedToErp,
        ErpSyncStatus = po.ErpSyncStatus,
        ErpSyncMessage = po.ErpSyncMessage,
        CreatedAtUtc = po.CreatedAtUtc,
        UpdatedAtUtc = po.UpdatedAtUtc,
        LastSyncedAtUtc = po.LastSyncedAtUtc,
        Lines = po.Lines.OrderBy(l => l.LineNumber).Select(l => new PurchaseOrderLineDto
        {
            PurchaseOrderLineId = l.PurchaseOrderLineId,
            OrderNumber = l.OrderNumber,
            LineNumber = l.LineNumber,
            ProductId = l.ProductId,
            ProductDescription = l.ProductDescription,
            ProductText = l.ProductText,
            WarehouseCode = l.WarehouseCode,
            UnitOfMeasure = l.UnitOfMeasure,
            Quantity = l.Quantity,
            DeliveredQuantity = l.DeliveredQuantity,
            UnitPrice = l.UnitPrice,
            CurrencyAmount = l.CurrencyAmount,
            AccountCode = l.AccountCode,
            TaxCode = l.TaxCode,
            LineStatus = l.LineStatus,
            DeliveryDate = l.DeliveryDate,
            RequisitionNumber = l.RequisitionNumber
        }).ToList()
    };

    private static DateTime? ParseUnit4Date(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        if (DateTime.TryParse(raw, out var parsed))
        {
            return parsed.Year <= 1901 ? null : parsed;
        }
        return null;
    }

    private static string? TruncateOrNull(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private static string Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength];
}
