using System;
using System.Collections.Generic;

namespace InventoryManagementSystem.Domain.Entities;

public partial class PurchaseOrder
{
    public long OrderNumber { get; set; }

    public string CompanyId { get; set; } = "GG";

    public string SupplierId { get; set; } = string.Empty;

    public DateTime OrderDate { get; set; } = DateTime.UtcNow;

    public DateTime? DeliveryDate { get; set; }

    public string OrderStatus { get; set; } = "O"; // O=Open, F=Finished/Delivered, C=Closed/Cancelled, T=Transferred

    public string OrderType { get; set; } = "10";

    public string CurrencyCode { get; set; } = "KES";

    public decimal ExchangeRate { get; set; } = 1.0m;

    public string? PaymentTermsId { get; set; } = "30";

    public string? PaymentMethod { get; set; } = "IE";

    public string? WarehouseCode { get; set; } = "STORE1";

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

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? LastSyncedAtUtc { get; set; }

    public virtual Supplier Supplier { get; set; } = null!;

    public virtual ICollection<PurchaseOrderLine> Lines { get; set; } = new List<PurchaseOrderLine>();
}
