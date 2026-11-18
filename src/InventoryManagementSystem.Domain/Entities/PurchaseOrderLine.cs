using System;

namespace InventoryManagementSystem.Domain.Entities;

public partial class PurchaseOrderLine
{
    public int PurchaseOrderLineId { get; set; }

    public long OrderNumber { get; set; }

    public int LineNumber { get; set; }

    public string ProductId { get; set; } = string.Empty;

    public string ProductDescription { get; set; } = string.Empty;

    public string? ProductText { get; set; }

    public string? WarehouseCode { get; set; } = "STORE1";

    public string UnitOfMeasure { get; set; } = "UN";

    public decimal Quantity { get; set; }

    public decimal DeliveredQuantity { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal CurrencyAmount { get; set; }

    public string? AccountCode { get; set; } = "41000";

    public string? TaxCode { get; set; } = "0";

    public string LineStatus { get; set; } = "O";

    public DateTime? DeliveryDate { get; set; }

    public long? RequisitionNumber { get; set; }

    public virtual PurchaseOrder PurchaseOrder { get; set; } = null!;

    public virtual Product Product { get; set; } = null!;
}
