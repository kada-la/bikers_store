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

public class ProductService : IProductService
{
    private const string DefaultFallbackCategoryId = "UNASSIGNED";

    private readonly IUnitOfWork _unitOfWork;
    private readonly IUnit4CatalogClient _catalogClient;
    private readonly IUnit4SupplierClient _supplierClient;

    public ProductService(
        IUnitOfWork unitOfWork,
        IUnit4CatalogClient catalogClient,
        IUnit4SupplierClient supplierClient)
    {
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _catalogClient = catalogClient ?? throw new ArgumentNullException(nameof(catalogClient));
        _supplierClient = supplierClient ?? throw new ArgumentNullException(nameof(supplierClient));
    }

    public async Task<IReadOnlyList<ProductListDto>> GetAllAsync(bool includeInactive = true)
    {
        var products = await _unitOfWork.Products.GetAllWithCategoryAsync(includeInactive);
        return products.Select(MapProductListDto).OrderBy(p => p.ProductName).ToList();
    }

    public async Task<IReadOnlyList<ProductListDto>> SearchAndFilterAsync(
        string? searchTerm,
        string? categoryId,
        bool includeInactive = true,
        string? warehouseCode = null,
        bool? onlyStocked = null)
    {
        var products = await _unitOfWork.Products.SearchProductsAsync(
            searchTerm?.Trim(),
            categoryId?.Trim(),
            includeInactive,
            warehouseCode?.Trim(),
            onlyStocked);

        return products.Select(MapProductListDto).OrderBy(p => p.ProductName).ToList();
    }

    public async Task<ProductDetailsDto?> GetDetailsAsync(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;

        var product = await _unitOfWork.Products.GetWithCategoryByIdAsync(id.Trim());
        if (product == null) return null;

        var totalSold = product.SaleItems.Sum(si => si.Quantity);
        var totalRev = product.SaleItems.Sum(si => si.TotalAmount ?? (si.Quantity * si.UnitPrice));

        return new ProductDetailsDto
        {
            ProductId = product.ProductId,
            ProductName = product.ProductName,
            CategoryId = product.CategoryId,
            CategoryName = product.Category?.CategoryName ?? string.Empty,
            SupplierId = product.SupplierId,
            SupplierName = product.Supplier?.SupplierName,
            Description = product.Description,
            Price = product.Price,
            StockQuantity = product.StockQuantity,
            ReservedQuantity = product.ReservedQuantity,
            UnitOfMeasure = product.UnitOfMeasure,
            WarehouseCode = product.WarehouseCode,
            IsStocked = product.IsStocked,
            ReorderLevel = product.ReorderLevel,
            TargetStockLevel = product.TargetStockLevel,
            IsActive = product.IsActive,
            LastSyncedAtUtc = product.LastSyncedAtUtc,
            TotalSoldUnits = totalSold,
            TotalRevenue = totalRev
        };
    }

    public async Task<ProductEditDto?> GetForEditAsync(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;

        var product = await _unitOfWork.Products.GetWithCategoryByIdAsync(id.Trim());
        if (product == null) return null;

        var activeCategories = await _unitOfWork.Categories.GetActiveCategoriesAsync();
        var categoryDtos = activeCategories
            .OrderBy(c => c.CategoryName)
            .Select(c => new CategoryLookupDto(c.CategoryId, c.CategoryName))
            .ToList();

        var activeSuppliers = await _unitOfWork.Suppliers.GetAllAsync();
        var supplierDtos = activeSuppliers
            .Where(s => s.IsActive)
            .OrderBy(s => s.SupplierName)
            .Select(s => new SupplierLookupDto(s.SupplierId, s.SupplierName, s.City, s.IsActive))
            .ToList();

        return new ProductEditDto
        {
            ProductId = product.ProductId,
            ProductName = product.ProductName,
            CategoryId = product.CategoryId,
            SupplierId = product.SupplierId,
            SupplierName = product.Supplier?.SupplierName,
            Description = product.Description,
            Price = product.Price,
            StockQuantity = product.StockQuantity,
            ReservedQuantity = product.ReservedQuantity,
            UnitOfMeasure = product.UnitOfMeasure,
            WarehouseCode = product.WarehouseCode,
            IsStocked = product.IsStocked,
            ReorderLevel = product.ReorderLevel,
            TargetStockLevel = product.TargetStockLevel,
            IsActive = product.IsActive,
            LastSyncedAtUtc = product.LastSyncedAtUtc,
            AvailableCategories = categoryDtos,
            AvailableSuppliers = supplierDtos
        };
    }

    public async Task<IReadOnlyList<ProductLookupDto>> GetAvailableForSaleLookupAsync()
    {
        var products = await _unitOfWork.Products.GetAllWithCategoryAsync(includeInactive: false);
        return products
            .Where(p => p.StockQuantity > 0)
            .OrderBy(p => p.ProductName)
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
    }

    public async Task<ProductLookupDto?> GetProductLookupByIdAsync(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;

        var product = await _unitOfWork.Products.GetWithCategoryByIdAsync(id.Trim());
        if (product == null) return null;

        return new ProductLookupDto(
            product.ProductId,
            product.ProductName,
            product.Price,
            product.StockQuantity,
            product.Category?.CategoryName ?? string.Empty,
            product.Supplier?.SupplierName,
            product.UnitOfMeasure,
            product.WarehouseCode);
    }

    public async Task<Result<string>> CreateAsync(ProductCreateDto model)
    {
        if (model == null)
            return Result.Failure<string>("Invalid product data.");

        if (model.Price < 0)
            return Result.Failure<string>("Product price must be zero or positive.");

        var categoryId = model.CategoryId?.Trim() ?? string.Empty;
        var categoryExists = await _unitOfWork.Categories.ExistsAsync(c => c.CategoryId == categoryId && c.IsActive);
        if (!categoryExists)
            return Result.Failure<string>("Selected category does not exist or is inactive.");

        if (!string.IsNullOrWhiteSpace(model.SupplierId))
        {
            var supplierExists = await _unitOfWork.Suppliers.ExistsAsync(model.SupplierId.Trim());
            if (!supplierExists)
                return Result.Failure<string>("Selected supplier does not exist.");
        }

        var trimmedName = model.ProductName.Trim();
        var nameExists = await _unitOfWork.Products.ExistsAsync(p => p.ProductName.ToLower() == trimmedName.ToLower());
        if (nameExists)
            return Result.Failure<string>($"Product with name '{trimmedName}' already exists.");

        var productId = string.IsNullOrWhiteSpace(model.ProductId)
            ? await GenerateUniqueProductCodeAsync()
            : model.ProductId.Trim().ToUpperInvariant();

        if (productId.Length > 50)
        {
            return Result.Failure<string>("Product SKU / Code cannot exceed 50 characters.");
        }

        var idExists = await _unitOfWork.Products.ExistsAsync(p => p.ProductId == productId);
        if (idExists)
            return Result.Failure<string>($"Product with SKU '{productId}' already exists.");

        var product = new Product
        {
            ProductId = productId,
            ProductName = trimmedName,
            CategoryId = categoryId,
            SupplierId = string.IsNullOrWhiteSpace(model.SupplierId) ? null : model.SupplierId.Trim(),
            Description = model.Description?.Trim(),
            Price = model.Price,
            StockQuantity = model.StockQuantity,
            ReservedQuantity = model.ReservedQuantity,
            UnitOfMeasure = string.IsNullOrWhiteSpace(model.UnitOfMeasure) ? "UN" : model.UnitOfMeasure.Trim().ToUpperInvariant(),
            WarehouseCode = string.IsNullOrWhiteSpace(model.WarehouseCode) ? null : model.WarehouseCode.Trim().ToUpperInvariant(),
            IsStocked = model.IsStocked,
            ReorderLevel = model.ReorderLevel,
            TargetStockLevel = model.TargetStockLevel,
            IsActive = model.IsActive
        };

        await _unitOfWork.Products.AddAsync(product);
        await _unitOfWork.CompleteAsync();

        return Result.Success(product.ProductId);
    }

    public async Task<Result> UpdateAsync(ProductEditDto model)
    {
        if (model == null || string.IsNullOrWhiteSpace(model.ProductId))
            return Result.Failure("Invalid product data.");

        if (model.Price < 0)
            return Result.Failure("Product price must be zero or positive.");

        var product = await _unitOfWork.Products.GetByIdAsync(model.ProductId.Trim());
        if (product == null)
            return Result.Failure("Product not found.");

        var categoryId = model.CategoryId?.Trim() ?? string.Empty;
        var categoryExists = await _unitOfWork.Categories.ExistsAsync(c => c.CategoryId == categoryId);
        if (!categoryExists)
            return Result.Failure("Selected category does not exist.");

        if (!string.IsNullOrWhiteSpace(model.SupplierId))
        {
            var supplierExists = await _unitOfWork.Suppliers.ExistsAsync(model.SupplierId.Trim());
            if (!supplierExists)
                return Result.Failure("Selected supplier does not exist.");
        }

        var trimmedName = model.ProductName.Trim();
        var duplicate = await _unitOfWork.Products.ExistsAsync(p =>
            p.ProductId != product.ProductId && p.ProductName.ToLower() == trimmedName.ToLower());
        if (duplicate)
            return Result.Failure($"Another product with name '{trimmedName}' already exists.");

        product.ProductName = trimmedName;
        product.CategoryId = categoryId;
        product.SupplierId = string.IsNullOrWhiteSpace(model.SupplierId) ? null : model.SupplierId.Trim();
        product.Description = model.Description?.Trim();
        product.Price = model.Price;
        product.StockQuantity = model.StockQuantity;
        product.ReservedQuantity = model.ReservedQuantity;
        product.UnitOfMeasure = string.IsNullOrWhiteSpace(model.UnitOfMeasure) ? null : model.UnitOfMeasure.Trim().ToUpperInvariant();
        product.WarehouseCode = string.IsNullOrWhiteSpace(model.WarehouseCode) ? null : model.WarehouseCode.Trim().ToUpperInvariant();
        product.IsStocked = model.IsStocked;
        product.ReorderLevel = model.ReorderLevel;
        product.TargetStockLevel = model.TargetStockLevel;
        product.IsActive = model.IsActive;

        _unitOfWork.Products.Update(product);
        await _unitOfWork.CompleteAsync();

        return Result.Success();
    }

    public async Task<Result> SoftDeleteAsync(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return Result.Failure("Product ID is required.");

        var product = await _unitOfWork.Products.GetByIdAsync(id.Trim());
        if (product == null)
            return Result.Failure("Product not found.");

        if (!product.IsActive)
            return Result.Failure("Product is already deactivated.");

        product.IsActive = false;
        _unitOfWork.Products.Update(product);
        await _unitOfWork.CompleteAsync();

        return Result.Success();
    }

    public async Task<Result> ReactivateAsync(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return Result.Failure("Product ID is required.");

        var product = await _unitOfWork.Products.GetByIdAsync(id.Trim());
        if (product == null)
            return Result.Failure("Product not found.");

        product.IsActive = true;
        _unitOfWork.Products.Update(product);
        await _unitOfWork.CompleteAsync();

        return Result.Success();
    }

    public async Task<Result<CatalogSyncSummaryDto>> SyncCatalogFromErpAsync(
        string? warehouseFilter = null,
        bool onlyStocked = false,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var summary = new CatalogSyncSummaryDto();
            var now = DateTime.UtcNow;

            // 1. Fetch Unit4 ERP catalog datasets concurrently (bounded single-page price fetch)
            var groupsTask = _catalogClient.GetProductGroupsAsync(cancellationToken);
            var productsTask = _catalogClient.GetProductsAsync(onlyActive: true, cancellationToken: cancellationToken);
            var stockTask = _catalogClient.GetStockLevelsAsync(warehouseFilter, cancellationToken);
            var priceTask = _catalogClient.GetPurchasePricesAsync(supplierId: "CM9998", maxPages: 1, cancellationToken: cancellationToken);

            await Task.WhenAll(groupsTask, productsTask, stockTask, priceTask);

            var erpGroupsResult = groupsTask.Result;
            var productsResult = productsTask.Result;
            var stockResult = stockTask.Result;
            var priceResult = priceTask.Result;

            if (erpGroupsResult.IsFailure)
            {
                return Result<CatalogSyncSummaryDto>.Failure(
                    erpGroupsResult.ErrorMessage ?? "Failed to fetch product groups from Unit4 ERP.",
                    erpGroupsResult.ErrorCode);
            }

            if (productsResult.IsFailure)
            {
                return Result<CatalogSyncSummaryDto>.Failure(
                    productsResult.ErrorMessage ?? "Failed to fetch products from Unit4 ERP.",
                    productsResult.ErrorCode);
            }

            // 2. Ensure missing Unit4 Product Groups exist as local categories (flat query without nav Includes)
            var existingCategories = await _unitOfWork.Categories.FindAsync(_ => true);
            var categoryMap = new Dictionary<string, Category>(StringComparer.OrdinalIgnoreCase);
            foreach (var cat in existingCategories)
            {
                categoryMap[cat.CategoryId] = cat;
            }

            foreach (var group in erpGroupsResult.Value!
                .Where(g => !string.IsNullOrWhiteSpace(g.ProductGroup))
                .GroupBy(g => g.ProductGroup!.Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First()))
            {
                var code = Truncate(group.ProductGroup!.Trim(), 50);
                if (categoryMap.ContainsKey(code))
                    continue;

                var name = Truncate(string.IsNullOrWhiteSpace(group.Description) ? code : group.Description.Trim(), 100);
                var isActive = string.IsNullOrWhiteSpace(group.Status) ||
                               string.Equals(group.Status.Trim(), "N", StringComparison.OrdinalIgnoreCase);

                var createdCat = new Category
                {
                    CategoryId = code,
                    CategoryName = name,
                    IsActive = isActive,
                    LastSyncedAtUtc = now
                };
                categoryMap[code] = createdCat;
                await _unitOfWork.Categories.AddAsync(createdCat);
                summary.CategoriesCreated++;
            }

            // 3. Aggregate stock levels & purchase prices
            var stockByProduct = AggregateStockLevels(
                stockResult.IsSuccess ? stockResult.Value! : Array.Empty<Unit4StockLevelDto>(),
                warehouseFilter);

            var priceByProduct = AggregatePurchasePrices(
                priceResult.IsSuccess ? priceResult.Value! : Array.Empty<Unit4PurchasePriceDto>());

            var distinctErpProducts = productsResult.Value!
                .Where(p => !string.IsNullOrWhiteSpace(p.ProductId))
                .GroupBy(p => p.ProductId!.Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .Where(p =>
                {
                    var prodCode = p.ProductId!.Trim();
                    stockByProduct.TryGetValue(prodCode, out var st);
                    var effectiveWarehouse = st?.PreferredWarehouse ?? p.InventoryInformation?.Warehouse?.Trim();
                    var isStocked = p.InventoryInformation?.IsStocked ?? (st != null);

                    if (onlyStocked && !isStocked)
                        return false;

                    if (!string.IsNullOrWhiteSpace(warehouseFilter) &&
                        !string.Equals(effectiveWarehouse, warehouseFilter.Trim(), StringComparison.OrdinalIgnoreCase))
                        return false;

                    return true;
                })
                .ToList();

            foreach (var missingGroup in distinctErpProducts
                .Select(p => string.IsNullOrWhiteSpace(p.ProductGroup) ? DefaultFallbackCategoryId : Truncate(p.ProductGroup.Trim(), 50))
                .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!categoryMap.ContainsKey(missingGroup))
                {
                    var fallbackCat = new Category
                    {
                        CategoryId = missingGroup,
                        CategoryName = missingGroup == DefaultFallbackCategoryId ? "Unassigned Category" : missingGroup,
                        IsActive = true,
                        LastSyncedAtUtc = now
                    };
                    categoryMap[missingGroup] = fallbackCat;
                    await _unitOfWork.Categories.AddAsync(fallbackCat);
                    summary.CategoriesCreated++;
                }
            }

            if (summary.CategoriesCreated > 0)
            {
                await _unitOfWork.CompleteAsync(cancellationToken);
            }

            // 4. Ensure referenced MainSupplierId vendors exist locally
            var existingSuppliers = await _unitOfWork.Suppliers.GetAllAsync();
            var supplierIds = new HashSet<string>(existingSuppliers.Select(s => s.SupplierId), StringComparer.OrdinalIgnoreCase);

            foreach (var supplierCode in distinctErpProducts
                .Select(p => p.MainSupplierId?.Trim())
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => Truncate(s!, 50))
                .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!supplierIds.Contains(supplierCode))
                {
                    await EnsureSupplierExistsAsync(supplierCode, supplierIds, now, cancellationToken);
                    summary.SuppliersAutoCreated++;
                }
            }

            if (summary.SuppliersAutoCreated > 0)
            {
                await _unitOfWork.CompleteAsync(cancellationToken);
            }

            // 5. Upsert Products (flat query without nav Includes)
            var existingProducts = await _unitOfWork.Products.FindAsync(_ => true);
            var productMap = new Dictionary<string, Product>(StringComparer.OrdinalIgnoreCase);
            foreach (var prod in existingProducts)
            {
                productMap[prod.ProductId] = prod;
            }

            foreach (var erp in distinctErpProducts)
            {
                var code = Truncate(erp.ProductId!.Trim(), 50);
                var catCode = string.IsNullOrWhiteSpace(erp.ProductGroup)
                    ? DefaultFallbackCategoryId
                    : Truncate(erp.ProductGroup.Trim(), 50);
                var mainSupplier = string.IsNullOrWhiteSpace(erp.MainSupplierId)
                    ? null
                    : Truncate(erp.MainSupplierId.Trim(), 50);

                stockByProduct.TryGetValue(code, out var stockAgg);
                priceByProduct.TryGetValue(code, out var priceRows);

                var existingProd = productMap.TryGetValue(code, out var found) ? found : null;
                var resolvedPrice = Math.Clamp(
                    ResolveBestPrice(erp, priceRows, mainSupplier, existingProd?.Price ?? 0m),
                    0m,
                    99_999_999.99m);

                if (priceRows != null && priceRows.Count > 0) summary.PriceRecordsApplied++;
                if (stockAgg != null) summary.StockRecordsApplied++;

                var warehouse = stockAgg?.PreferredWarehouse ??
                                (string.IsNullOrWhiteSpace(erp.InventoryInformation?.Warehouse) ? null : Truncate(erp.InventoryInformation.Warehouse.Trim(), 50));

                var stockQty = stockAgg?.TotalStock ?? 0;
                var reservedQty = stockAgg?.TotalReserved ?? 0;
                var isStocked = erp.InventoryInformation?.IsStocked ?? (stockAgg != null);
                var uom = string.IsNullOrWhiteSpace(erp.Unit) ? "UN" : Truncate(erp.Unit.Trim().ToUpperInvariant(), 20);
                var name = Truncate(string.IsNullOrWhiteSpace(erp.ProductDescription) ? code : erp.ProductDescription.Trim(), 200);
                var desc = BuildProductDescription(erp);
                var isActive = string.IsNullOrWhiteSpace(erp.Status) || string.Equals(erp.Status.Trim(), "N", StringComparison.OrdinalIgnoreCase);
                var erpReorder = erp.PurchaseInformation?.OrderPoint is > 0
                    ? Convert.ToInt32(Math.Round(erp.PurchaseInformation.OrderPoint.Value, MidpointRounding.AwayFromZero))
                    : (int?)null;
                var erpTarget = erp.PurchaseInformation?.MaxStockLevel is > 0
                    ? Convert.ToInt32(Math.Round(erp.PurchaseInformation.MaxStockLevel.Value, MidpointRounding.AwayFromZero))
                    : (int?)null;

                if (existingProd != null)
                {
                    existingProd.ProductName = name;
                    existingProd.CategoryId = catCode;
                    existingProd.SupplierId = mainSupplier;
                    existingProd.Description = desc ?? existingProd.Description;
                    existingProd.Price = resolvedPrice;
                    existingProd.StockQuantity = stockQty;
                    existingProd.ReservedQuantity = reservedQty;
                    existingProd.UnitOfMeasure = uom;
                    existingProd.WarehouseCode = warehouse;
                    existingProd.IsStocked = isStocked;
                    if (erpReorder.HasValue) existingProd.ReorderLevel = erpReorder.Value;
                    if (erpTarget.HasValue) existingProd.TargetStockLevel = Math.Max(erpTarget.Value, existingProd.ReorderLevel + 1);
                    existingProd.IsActive = isActive;
                    existingProd.LastSyncedAtUtc = now;

                    _unitOfWork.Products.Update(existingProd);
                    summary.ProductsUpdated++;
                }
                else
                {
                    var reorder = erpReorder ?? 10;
                    var target = Math.Max(erpTarget ?? 50, reorder + 1);
                    var createdProd = new Product
                    {
                        ProductId = code,
                        ProductName = name,
                        CategoryId = catCode,
                        SupplierId = mainSupplier,
                        Description = desc,
                        Price = resolvedPrice,
                        StockQuantity = stockQty,
                        ReservedQuantity = reservedQty,
                        UnitOfMeasure = uom,
                        WarehouseCode = warehouse,
                        IsStocked = isStocked,
                        ReorderLevel = reorder,
                        TargetStockLevel = target,
                        IsActive = isActive,
                        LastSyncedAtUtc = now
                    };
                    productMap[code] = createdProd;
                    await _unitOfWork.Products.AddAsync(createdProd);
                    summary.ProductsCreated++;
                }
            }

            await _unitOfWork.CompleteAsync(cancellationToken);

            summary.SyncedAtUtc = now;
            summary.Message = $"Synced {summary.ProductsCreated + summary.ProductsUpdated} products " +
                              $"({summary.ProductsCreated} new, {summary.ProductsUpdated} updated) and " +
                              $"{summary.CategoriesCreated} new categories from Unit4 ERP.";

            return Result.Success(summary);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return Result<CatalogSyncSummaryDto>.Failure($"ERP catalog synchronization failed: {ex.InnerException?.Message ?? ex.Message}");
        }
    }

    public async Task<Result<ProductDetailsDto>> SyncProductByIdFromErpAsync(
        string productId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(productId))
                return Result.Failure<ProductDetailsDto>("Product ID is required.");

            var normalizedId = productId.Trim();
            var erpResult = await _catalogClient.GetProductByIdAsync(normalizedId, cancellationToken);
            if (erpResult.IsFailure || erpResult.Value == null)
            {
                return Result<ProductDetailsDto>.Failure(
                    erpResult.ErrorMessage ?? $"Product '{normalizedId}' not found in Unit4 ERP.",
                    erpResult.ErrorCode);
            }

            var erp = erpResult.Value;
            var now = DateTime.UtcNow;

            // Ensure Category exists
            var catCode = string.IsNullOrWhiteSpace(erp.ProductGroup)
                ? DefaultFallbackCategoryId
                : Truncate(erp.ProductGroup.Trim(), 50);

            if (!await _unitOfWork.Categories.ExistsAsync(c => c.CategoryId == catCode))
            {
                var groupsRes = await _catalogClient.GetProductGroupsAsync(cancellationToken);
                var matchedGroup = groupsRes.IsSuccess
                    ? groupsRes.Value!.FirstOrDefault(g => string.Equals(g.ProductGroup?.Trim(), catCode, StringComparison.OrdinalIgnoreCase))
                    : null;

                await _unitOfWork.Categories.AddAsync(new Category
                {
                    CategoryId = catCode,
                    CategoryName = Truncate(matchedGroup?.Description?.Trim() ?? (catCode == DefaultFallbackCategoryId ? "Unassigned Category" : catCode), 100),
                    IsActive = true,
                    LastSyncedAtUtc = now
                });
                await _unitOfWork.CompleteAsync(cancellationToken);
            }

            // Ensure Supplier exists if present
            var mainSupplier = string.IsNullOrWhiteSpace(erp.MainSupplierId)
                ? null
                : Truncate(erp.MainSupplierId.Trim(), 50);

            if (mainSupplier != null && !await _unitOfWork.Suppliers.ExistsAsync(mainSupplier))
            {
                await EnsureSupplierExistsAsync(mainSupplier, new HashSet<string>(StringComparer.OrdinalIgnoreCase), now, cancellationToken);
                await _unitOfWork.CompleteAsync(cancellationToken);
            }

            var stockTask = _catalogClient.GetStockLevelsAsync(erp.InventoryInformation?.Warehouse, cancellationToken);
            var priceTask = _catalogClient.GetPurchasePricesAsync(normalizedId, maxPages: 1, cancellationToken: cancellationToken);
            await Task.WhenAll(stockTask, priceTask);

            var stockRes = stockTask.Result;
            var priceRes = priceTask.Result;

            var stockByProduct = AggregateStockLevels(
                stockRes.IsSuccess ? stockRes.Value! : Array.Empty<Unit4StockLevelDto>(),
                erp.InventoryInformation?.Warehouse);
            var priceByProduct = AggregatePurchasePrices(
                priceRes.IsSuccess ? priceRes.Value! : Array.Empty<Unit4PurchasePriceDto>());

            stockByProduct.TryGetValue(normalizedId, out var stockAgg);
            priceByProduct.TryGetValue(normalizedId, out var priceRows);

            var existing = await _unitOfWork.Products.GetByIdAsync(normalizedId);
            var resolvedPrice = Math.Clamp(
                ResolveBestPrice(erp, priceRows, mainSupplier, existing?.Price ?? 0m),
                0m,
                99_999_999.99m);
            var warehouse = stockAgg?.PreferredWarehouse ?? erp.InventoryInformation?.Warehouse?.Trim();
            var uom = string.IsNullOrWhiteSpace(erp.Unit) ? "UN" : Truncate(erp.Unit.Trim().ToUpperInvariant(), 20);
            var name = Truncate(string.IsNullOrWhiteSpace(erp.ProductDescription) ? normalizedId : erp.ProductDescription.Trim(), 200);
            var desc = BuildProductDescription(erp);
            var isActive = string.IsNullOrWhiteSpace(erp.Status) || string.Equals(erp.Status.Trim(), "N", StringComparison.OrdinalIgnoreCase);
            var erpReorder = erp.PurchaseInformation?.OrderPoint is > 0
                ? Convert.ToInt32(Math.Round(erp.PurchaseInformation.OrderPoint.Value, MidpointRounding.AwayFromZero))
                : (int?)null;
            var erpTarget = erp.PurchaseInformation?.MaxStockLevel is > 0
                ? Convert.ToInt32(Math.Round(erp.PurchaseInformation.MaxStockLevel.Value, MidpointRounding.AwayFromZero))
                : (int?)null;

            if (existing != null)
            {
                existing.ProductName = name;
                existing.CategoryId = catCode;
                existing.SupplierId = mainSupplier;
                existing.Description = desc ?? existing.Description;
                existing.Price = resolvedPrice;
                existing.StockQuantity = stockAgg?.TotalStock ?? 0;
                existing.ReservedQuantity = stockAgg?.TotalReserved ?? 0;
                existing.UnitOfMeasure = uom;
                existing.WarehouseCode = string.IsNullOrWhiteSpace(warehouse) ? null : Truncate(warehouse, 50);
                existing.IsStocked = erp.InventoryInformation?.IsStocked ?? (stockAgg != null);
                if (erpReorder.HasValue) existing.ReorderLevel = erpReorder.Value;
                if (erpTarget.HasValue) existing.TargetStockLevel = Math.Max(erpTarget.Value, existing.ReorderLevel + 1);
                existing.IsActive = isActive;
                existing.LastSyncedAtUtc = now;

                _unitOfWork.Products.Update(existing);
            }
            else
            {
                var reorder = erpReorder ?? 10;
                var target = Math.Max(erpTarget ?? 50, reorder + 1);
                await _unitOfWork.Products.AddAsync(new Product
                {
                    ProductId = Truncate(normalizedId, 50),
                    ProductName = name,
                    CategoryId = catCode,
                    SupplierId = mainSupplier,
                    Description = desc,
                    Price = resolvedPrice,
                    StockQuantity = stockAgg?.TotalStock ?? 0,
                    ReservedQuantity = stockAgg?.TotalReserved ?? 0,
                    UnitOfMeasure = uom,
                    WarehouseCode = string.IsNullOrWhiteSpace(warehouse) ? null : Truncate(warehouse, 50),
                    IsStocked = erp.InventoryInformation?.IsStocked ?? (stockAgg != null),
                    ReorderLevel = reorder,
                    TargetStockLevel = target,
                    IsActive = isActive,
                    LastSyncedAtUtc = now
                });
            }

            await _unitOfWork.CompleteAsync(cancellationToken);

            var details = await GetDetailsAsync(normalizedId);
            return details != null
                ? Result.Success(details)
                : Result.Failure<ProductDetailsDto>("Product synced but could not be reloaded.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return Result<ProductDetailsDto>.Failure($"Product sync failed: {ex.InnerException?.Message ?? ex.Message}");
        }
    }

    private async Task EnsureSupplierExistsAsync(
        string supplierCode,
        HashSet<string> supplierIds,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var erpSupplier = await _supplierClient.GetSupplierAsync(supplierCode, null, cancellationToken);
        Supplier supplierEntity;

        if (erpSupplier.IsSuccess && erpSupplier.Value != null)
        {
            var s = erpSupplier.Value;
            supplierEntity = new Supplier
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
            supplierEntity = new Supplier
            {
                SupplierId = supplierCode,
                SupplierName = supplierCode,
                Status = "N",
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
        }

        await _unitOfWork.Suppliers.AddAsync(supplierEntity);
        supplierIds.Add(supplierCode);
    }

    private async Task<string> GenerateUniqueProductCodeAsync()
    {
        string candidate;
        do
        {
            candidate = $"PRD-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        }
        while (await _unitOfWork.Products.ExistsAsync(p => p.ProductId == candidate));

        return candidate;
    }

    private sealed record StockAggregate(int TotalStock, int TotalReserved, string? PreferredWarehouse);

    private static Dictionary<string, StockAggregate> AggregateStockLevels(
        IReadOnlyList<Unit4StockLevelDto> stockLevels,
        string? warehouseFilter)
    {
        var result = new Dictionary<string, StockAggregate>(StringComparer.OrdinalIgnoreCase);

        foreach (var group in stockLevels
            .Where(s => !string.IsNullOrWhiteSpace(s.Product))
            .GroupBy(s => s.Product!.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            var rows = group.ToList();
            if (!string.IsNullOrWhiteSpace(warehouseFilter))
            {
                var matchingWh = rows
                    .Where(r => string.Equals(r.Warehouse?.Trim(), warehouseFilter.Trim(), StringComparison.OrdinalIgnoreCase))
                    .ToList();
                if (matchingWh.Count > 0)
                    rows = matchingWh;
            }

            var totalStock = Math.Max(0, Convert.ToInt32(Math.Round(rows.Sum(r => r.StockQuantity), MidpointRounding.AwayFromZero)));
            var totalReserved = Math.Max(0, Convert.ToInt32(Math.Round(rows.Sum(r => r.Reserved), MidpointRounding.AwayFromZero)));
            var preferredWarehouse = rows
                .Select(r => r.Warehouse?.Trim())
                .FirstOrDefault(w => !string.IsNullOrWhiteSpace(w));

            result[group.Key] = new StockAggregate(totalStock, totalReserved, preferredWarehouse);
        }

        return result;
    }

    private static Dictionary<string, List<Unit4PurchasePriceDto>> AggregatePurchasePrices(
        IReadOnlyList<Unit4PurchasePriceDto> prices)
    {
        var map = new Dictionary<string, List<Unit4PurchasePriceDto>>(StringComparer.OrdinalIgnoreCase);
        foreach (var price in prices.Where(p => !string.IsNullOrWhiteSpace(p.SupplierProduct)))
        {
            var key = price.SupplierProduct!.Trim();
            if (!map.TryGetValue(key, out var list))
            {
                list = new List<Unit4PurchasePriceDto>();
                map[key] = list;
            }
            list.Add(price);
        }
        return map;
    }

    private static decimal ResolveBestPrice(
        Unit4ProductObjectDto erp,
        List<Unit4PurchasePriceDto>? prices,
        string? mainSupplierId,
        decimal existingPrice)
    {
        if (prices != null && prices.Count > 0)
        {
            var now = DateTime.UtcNow;
            var activeRows = prices
                .Where(p => p.UnitPrice > 0 &&
                            (!DateTime.TryParse(p.DateFrom, out var from) || from <= now) &&
                            (!DateTime.TryParse(p.DateTo, out var to) || to >= now))
                .ToList();

            var supplierMatch = !string.IsNullOrWhiteSpace(mainSupplierId)
                ? activeRows.FirstOrDefault(p => string.Equals(p.SupplierId?.Trim(), mainSupplierId, StringComparison.OrdinalIgnoreCase))
                : null;

            if (supplierMatch != null) return supplierMatch.UnitPrice;
            if (activeRows.Count > 0) return activeRows[0].UnitPrice;

            var anyPositive = prices.FirstOrDefault(p => p.UnitPrice > 0);
            if (anyPositive != null) return anyPositive.UnitPrice;
        }

        if (erp.InventoryInformation?.AverageStockValue is > 0)
            return Math.Round(erp.InventoryInformation.AverageStockValue.Value, 2, MidpointRounding.AwayFromZero);

        if (erp.PurchasePricing?.StandardCost is > 0)
            return Math.Round(erp.PurchasePricing.StandardCost.Value, 2, MidpointRounding.AwayFromZero);

        if (erp.SalesPricing?.SalesPrice is > 0)
            return Math.Round(erp.SalesPricing.SalesPrice.Value, 2, MidpointRounding.AwayFromZero);

        return existingPrice > 0 ? existingPrice : 0m;
    }

    private static string? BuildProductDescription(Unit4ProductObjectDto erp)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(erp.Gtin) &&
            !string.Equals(erp.Gtin.Trim(), erp.ProductId?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            parts.Add($"GTIN: {erp.Gtin.Trim()}");
        }

        if (!string.IsNullOrWhiteSpace(erp.PurchaseInformation?.PurchaseRule))
            parts.Add($"Rule: {erp.PurchaseInformation.PurchaseRule.Trim()}");

        if (erp.PurchaseInformation?.OrderPoint is > 0)
            parts.Add($"Reorder Pt: {erp.PurchaseInformation.OrderPoint.Value:0.##}");

        if (!string.IsNullOrWhiteSpace(erp.PurchasePricing?.ContractId))
            parts.Add($"Contract: {erp.PurchasePricing.ContractId.Trim()}");

        return parts.Count > 0 ? Truncate(string.Join(" | ", parts), 255) : null;
    }

    private static ProductListDto MapProductListDto(Product p) => new()
    {
        ProductId = p.ProductId,
        ProductName = p.ProductName,
        CategoryId = p.CategoryId,
        CategoryName = p.Category?.CategoryName ?? string.Empty,
        SupplierId = p.SupplierId,
        SupplierName = p.Supplier?.SupplierName,
        Description = p.Description,
        Price = p.Price,
        StockQuantity = p.StockQuantity,
        ReservedQuantity = p.ReservedQuantity,
        UnitOfMeasure = p.UnitOfMeasure,
        WarehouseCode = p.WarehouseCode,
        IsStocked = p.IsStocked,
        ReorderLevel = p.ReorderLevel,
        TargetStockLevel = p.TargetStockLevel,
        IsActive = p.IsActive,
        LastSyncedAtUtc = p.LastSyncedAtUtc
    };

    private static string? TruncateOrNull(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private static string Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength];
}
