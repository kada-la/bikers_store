using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace InventoryManagementSystem.Application.DTOs;

public sealed class PurchaseOrderListDto
{
    public long OrderNumber { get; set; }
    public string CompanyId { get; set; } = "GG";
    public string SupplierId { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public DateTime OrderDate { get; set; }
    public DateTime? DeliveryDate { get; set; }
    public string OrderStatus { get; set; } = "O";
    public string StatusLabel => FormatPoStatus(OrderStatus);
    public string CurrencyCode { get; set; } = "KES";
    public decimal TotalCurrencyAmount { get; set; }
    public string? WarehouseCode { get; set; }
    public string? RequestedBy { get; set; }
    public string? Responsible { get; set; }
    public int LineCount { get; set; }
    public decimal TotalOrderedUnits { get; set; }
    public decimal TotalDeliveredUnits { get; set; }
    public bool IsSyncedToErp { get; set; }
    public string? ErpSyncStatus { get; set; }
    public DateTime? LastSyncedAtUtc { get; set; }

    public static string FormatPoStatus(string? code) => code?.Trim().ToUpperInvariant() switch
    {
        "O" => "Open",
        "F" => "Fulfilled",
        "C" => "Cancelled",
        "T" => "Terminated",
        "N" => "New",
        _ => string.IsNullOrWhiteSpace(code) ? "Open" : code.Trim().ToUpperInvariant()
    };
}

public sealed class PurchaseOrderLineDto
{
    public int PurchaseOrderLineId { get; set; }
    public long OrderNumber { get; set; }
    public int LineNumber { get; set; }
    public string ProductId { get; set; } = string.Empty;
    public string ProductDescription { get; set; } = string.Empty;
    public string? ProductText { get; set; }
    public string? WarehouseCode { get; set; }
    public string UnitOfMeasure { get; set; } = "UN";
    public decimal Quantity { get; set; }
    public decimal DeliveredQuantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal CurrencyAmount { get; set; }
    public string? AccountCode { get; set; }
    public string? TaxCode { get; set; }
    public string LineStatus { get; set; } = "O";
    public DateTime? DeliveryDate { get; set; }
    public long? RequisitionNumber { get; set; }
}

public sealed class PurchaseOrderDetailsDto
{
    public long OrderNumber { get; set; }
    public string CompanyId { get; set; } = "GG";
    public string SupplierId { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public DateTime OrderDate { get; set; }
    public DateTime? DeliveryDate { get; set; }
    public string OrderStatus { get; set; } = "O";
    public string StatusLabel => PurchaseOrderListDto.FormatPoStatus(OrderStatus);
    public string OrderType { get; set; } = "10";
    public string CurrencyCode { get; set; } = "KES";
    public decimal ExchangeRate { get; set; } = 1.0m;
    public string? PaymentTermsId { get; set; }
    public string? PaymentMethod { get; set; }
    public string? WarehouseCode { get; set; }
    public string? RequestedBy { get; set; }
    public string? Responsible { get; set; }
    public string? ExternalReference { get; set; }
    public string? HeaderText { get; set; }
    public string? DeliveryAddress { get; set; }
    public decimal TotalCurrencyAmount { get; set; }
    public long? RequisitionNumber { get; set; }
    public bool IsSyncedToErp { get; set; }
    public string? ErpSyncStatus { get; set; }
    public string? ErpSyncMessage { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public DateTime? LastSyncedAtUtc { get; set; }
    public List<PurchaseOrderLineDto> Lines { get; set; } = new();
}

public sealed class PurchaseOrderLineCreateDto
{
    [Required(ErrorMessage = "Product is required.")]
    public string ProductId { get; set; } = string.Empty;

    public string? ProductDescription { get; set; }

    [StringLength(500)]
    public string? ProductText { get; set; }

    [Range(0.01, 1000000, ErrorMessage = "Quantity must be greater than zero.")]
    public decimal Quantity { get; set; } = 1m;

    [Range(0.00, 99999999, ErrorMessage = "Unit price must be zero or positive.")]
    public decimal UnitPrice { get; set; }

    [StringLength(20)]
    public string UnitOfMeasure { get; set; } = "UN";

    [StringLength(50)]
    public string WarehouseCode { get; set; } = "STORE1";

    [StringLength(50)]
    public string AccountCode { get; set; } = "41000";

    public DateTime? DeliveryDate { get; set; }
}

public sealed class PurchaseOrderCreateDto
{
    [Required(ErrorMessage = "Supplier is required.")]
    public string SupplierId { get; set; } = string.Empty;

    [Required]
    public DateTime OrderDate { get; set; } = DateTime.UtcNow.Date;

    public DateTime? DeliveryDate { get; set; } = DateTime.UtcNow.Date.AddDays(7);

    [Required]
    [StringLength(10)]
    public string CurrencyCode { get; set; } = "KES";

    [StringLength(50)]
    public string WarehouseCode { get; set; } = "STORE1";

    [StringLength(20)]
    public string PaymentTermsId { get; set; } = "30";

    [StringLength(20)]
    public string PaymentMethod { get; set; } = "IE";

    [StringLength(100)]
    public string? RequestedBy { get; set; } = "PO07";

    [StringLength(200)]
    public string? ExternalReference { get; set; }

    [StringLength(500)]
    public string? HeaderText { get; set; }

    [StringLength(500)]
    public string? DeliveryAddress { get; set; } = "United Nations Avenue, Gigiri, 00100 Nairobi, Kenya";

    public bool SubmitToErp { get; set; } = true;

    public List<PurchaseOrderLineCreateDto> Lines { get; set; } = new();

    public IReadOnlyList<SupplierLookupDto> AvailableSuppliers { get; set; } = Array.Empty<SupplierLookupDto>();
    public IReadOnlyList<ProductLookupDto> AvailableProducts { get; set; } = Array.Empty<ProductLookupDto>();
}

public sealed class ReplenishmentSuggestionDto
{
    public string ProductId { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string? SupplierId { get; set; }
    public string? SupplierName { get; set; }
    public string WarehouseCode { get; set; } = "STORE1";
    public string UnitOfMeasure { get; set; } = "UN";
    public int StockQuantity { get; set; }
    public int ReservedQuantity { get; set; }
    public int AvailableQuantity { get; set; }
    public int ReorderLevel { get; set; }
    public int TargetStockLevel { get; set; }
    public int RecommendedQuantity { get; set; }
    public decimal EstimatedUnitPrice { get; set; }
    public decimal EstimatedLineTotal => Math.Round(RecommendedQuantity * EstimatedUnitPrice, 2, MidpointRounding.AwayFromZero);
    public string Severity => AvailableQuantity <= 0 ? "Critical" : "Low";
}

public sealed class PurchaseOrderSyncSummaryDto
{
    public int OrdersCreated { get; set; }
    public int OrdersUpdated { get; set; }
    public int LinesSynced { get; set; }
    public int SuppliersAutoCreated { get; set; }
    public int ProductsAutoCreated { get; set; }
    public DateTime SyncedAtUtc { get; set; } = DateTime.UtcNow;
    public string Message { get; set; } = string.Empty;
}

public sealed class RequisitionSummaryDto
{
    public long OrderNumber { get; set; }
    public string CompanyId { get; set; } = "GG";
    public string? RequestedBy { get; set; }
    public string? RequisitionerId { get; set; }
    public string? RequisitionName { get; set; }
    public int LineCount { get; set; }
    public decimal TotalCurrencyAmount { get; set; }
    public string CurrencyCode { get; set; } = "KES";
    public long? LinkedPurchaseOrder { get; set; }
    public List<RequisitionLineSummaryDto> Lines { get; set; } = new();
}

public sealed class RequisitionLineSummaryDto
{
    public int OrderLineNumber { get; set; }
    public string? ProductId { get; set; }
    public string? ProductDescription { get; set; }
    public string? SupplierId { get; set; }
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "UN";
    public decimal UnitPrice { get; set; }
    public decimal CurrencyAmount { get; set; }
    public string CurrencyCode { get; set; } = "KES";
    public long? PurchaseOrder { get; set; }
    public string? LineStatus { get; set; }
    public string? WorkflowState { get; set; }
    public string? Warehouse { get; set; }
}
