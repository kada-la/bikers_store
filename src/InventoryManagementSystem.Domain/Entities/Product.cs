using System;
using System.Collections.Generic;

namespace InventoryManagementSystem.Domain.Entities;

public partial class Product
{
    public string ProductId { get; set; } = string.Empty;

    public string ProductName { get; set; } = null!;

    public string CategoryId { get; set; } = string.Empty;

    public string? Description { get; set; }

    public decimal Price { get; set; }

    public int StockQuantity { get; set; }

    public int ReservedQuantity { get; set; }

    public string? UnitOfMeasure { get; set; }

    public string? WarehouseCode { get; set; }

    public bool IsStocked { get; set; } = true;

    public int ReorderLevel { get; set; } = 10;

    public int TargetStockLevel { get; set; } = 50;

    public bool IsActive { get; set; }

    public string? SupplierId { get; set; }

    public DateTime? LastSyncedAtUtc { get; set; }

    // Navigation property for the related category
    public virtual Category Category { get; set; } = null!;

    // Navigation property for the related supplier
    public virtual Supplier? Supplier { get; set; }

    public virtual ICollection<SaleItem> SaleItems { get; set; } = new List<SaleItem>();

    public virtual ICollection<PurchaseOrderLine> PurchaseOrderLines { get; set; } = new List<PurchaseOrderLine>();
}
