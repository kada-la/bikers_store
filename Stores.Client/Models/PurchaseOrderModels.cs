namespace Stores.Client.Models;

public sealed class PurchaseOrderFilterModel
{
    public string? SearchTerm { get; set; }
    public string? Status { get; set; }
    public string? SupplierId { get; set; }
    public string? WarehouseCode { get; set; }
    public string ActiveTab { get; set; } = "orders";
    public string? ReorderWarehouse { get; set; } = "STORE1";
}

public sealed class SyncSinglePoInputModel
{
    public long? OrderNumber { get; set; }
}
