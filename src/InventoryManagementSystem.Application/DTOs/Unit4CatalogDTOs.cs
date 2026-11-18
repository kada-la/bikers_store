using System;
using System.Text.Json.Serialization;

namespace InventoryManagementSystem.Application.DTOs;

/// <summary>
/// Represents a Unit4 Product Group returned by GET /v1/objects/product-groups-info.
/// Maps to local Category (CategoryId = ProductGroup, CategoryName = Description).
/// </summary>
public sealed class Unit4ProductGroupInfoDto
{
    [JsonPropertyName("companyId")]
    public string? CompanyId { get; set; }

    [JsonPropertyName("productGroup")]
    public string? ProductGroup { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("consumptionAccount")]
    public string? ConsumptionAccount { get; set; }

    [JsonPropertyName("costAccount")]
    public string? CostAccount { get; set; }

    [JsonPropertyName("saleAccount")]
    public string? SaleAccount { get; set; }

    [JsonPropertyName("inventoryAccount")]
    public string? InventoryAccount { get; set; }
}

/// <summary>
/// Represents a Unit4 Product object returned by GET /v1/objects/products.
/// </summary>
public sealed class Unit4ProductObjectDto
{
    [JsonPropertyName("companyId")]
    public string? CompanyId { get; set; }

    [JsonPropertyName("productId")]
    public string? ProductId { get; set; }

    [JsonPropertyName("productDescription")]
    public string? ProductDescription { get; set; }

    [JsonPropertyName("productGroup")]
    public string? ProductGroup { get; set; }

    [JsonPropertyName("mainSupplierId")]
    public string? MainSupplierId { get; set; }

    [JsonPropertyName("unit")]
    public string? Unit { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("articleId")]
    public int? ArticleId { get; set; }

    [JsonPropertyName("gtin")]
    public string? Gtin { get; set; }

    [JsonPropertyName("forPurchase")]
    public bool? ForPurchase { get; set; }

    [JsonPropertyName("forSale")]
    public bool? ForSale { get; set; }

    [JsonPropertyName("inventoryInformation")]
    public Unit4ProductInventoryInfoDto? InventoryInformation { get; set; }

    [JsonPropertyName("purchaseInformation")]
    public Unit4ProductPurchaseInfoDto? PurchaseInformation { get; set; }

    [JsonPropertyName("purchasePricing")]
    public Unit4ProductPurchasePricingDto? PurchasePricing { get; set; }

    [JsonPropertyName("salesPricing")]
    public Unit4ProductSalesPricingDto? SalesPricing { get; set; }
}

public sealed class Unit4ProductInventoryInfoDto
{
    [JsonPropertyName("warehouse")]
    public string? Warehouse { get; set; }

    [JsonPropertyName("locationCode")]
    public string? LocationCode { get; set; }

    [JsonPropertyName("isStocked")]
    public bool? IsStocked { get; set; }

    [JsonPropertyName("averageStockValue")]
    public decimal? AverageStockValue { get; set; }
}

public sealed class Unit4ProductPurchaseInfoDto
{
    [JsonPropertyName("maxStockLevel")]
    public decimal? MaxStockLevel { get; set; }

    [JsonPropertyName("orderPoint")]
    public decimal? OrderPoint { get; set; }

    [JsonPropertyName("orderQuantity")]
    public decimal? OrderQuantity { get; set; }

    [JsonPropertyName("purchaseRule")]
    public string? PurchaseRule { get; set; }

    [JsonPropertyName("taxCode")]
    public string? TaxCode { get; set; }
}

public sealed class Unit4ProductPurchasePricingDto
{
    [JsonPropertyName("contractControl")]
    public string? ContractControl { get; set; }

    [JsonPropertyName("contractId")]
    public string? ContractId { get; set; }

    [JsonPropertyName("standardCost")]
    public decimal? StandardCost { get; set; }
}

public sealed class Unit4ProductSalesPricingDto
{
    [JsonPropertyName("addUp")]
    public decimal? AddUp { get; set; }

    [JsonPropertyName("priceGroup")]
    public string? PriceGroup { get; set; }

    [JsonPropertyName("salesPrice")]
    public decimal? SalesPrice { get; set; }
}

/// <summary>
/// Represents a Unit4 Stock Level record returned by GET /v1/objects/stock-levels.
/// </summary>
public sealed class Unit4StockLevelDto
{
    [JsonPropertyName("companyId")]
    public string? CompanyId { get; set; }

    [JsonPropertyName("warehouse")]
    public string? Warehouse { get; set; }

    [JsonPropertyName("product")]
    public string? Product { get; set; }

    [JsonPropertyName("productDescription")]
    public string? ProductDescription { get; set; }

    [JsonPropertyName("location")]
    public string? Location { get; set; }

    [JsonPropertyName("stockQuantity")]
    public decimal StockQuantity { get; set; }

    [JsonPropertyName("available")]
    public decimal Available { get; set; }

    [JsonPropertyName("reserved")]
    public decimal Reserved { get; set; }

    [JsonPropertyName("unit")]
    public string? Unit { get; set; }

    [JsonPropertyName("amount")]
    public decimal Amount { get; set; }
}

/// <summary>
/// Represents a Unit4 Purchase Price record returned by GET /v1/objects/purchase-prices.
/// </summary>
public sealed class Unit4PurchasePriceDto
{
    [JsonPropertyName("companyId")]
    public string? CompanyId { get; set; }

    [JsonPropertyName("supplierId")]
    public string? SupplierId { get; set; }

    [JsonPropertyName("supplierProduct")]
    public string? SupplierProduct { get; set; }

    [JsonPropertyName("supplierProductDescription")]
    public string? SupplierProductDescription { get; set; }

    [JsonPropertyName("currencyCode")]
    public string? CurrencyCode { get; set; }

    [JsonPropertyName("unit")]
    public string? Unit { get; set; }

    [JsonPropertyName("unitPrice")]
    public decimal UnitPrice { get; set; }

    [JsonPropertyName("minimumOrderQuantity")]
    public decimal? MinimumOrderQuantity { get; set; }

    [JsonPropertyName("leadTime")]
    public int? LeadTime { get; set; }

    [JsonPropertyName("dateFrom")]
    public string? DateFrom { get; set; }

    [JsonPropertyName("dateTo")]
    public string? DateTo { get; set; }
}

/// <summary>
/// Summary returned after syncing Unit4 product groups, products, stock levels, and purchase prices.
/// </summary>
public sealed class CatalogSyncSummaryDto
{
    public int CategoriesCreated { get; set; }
    public int CategoriesUpdated { get; set; }
    public int ProductsCreated { get; set; }
    public int ProductsUpdated { get; set; }
    public int StockRecordsApplied { get; set; }
    public int PriceRecordsApplied { get; set; }
    public int SuppliersAutoCreated { get; set; }
    public DateTime SyncedAtUtc { get; set; } = DateTime.UtcNow;
    public string Message { get; set; } = string.Empty;
}
