using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace InventoryManagementSystem.Application.DTOs;

public class ProductListDto
{
    public string ProductId { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string CategoryId { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string? SupplierId { get; set; }
    public string? SupplierName { get; set; }
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
    public int ReservedQuantity { get; set; }
    public int AvailableQuantity => Math.Max(0, StockQuantity - ReservedQuantity);
    public string? UnitOfMeasure { get; set; }
    public string? WarehouseCode { get; set; }
    public bool IsStocked { get; set; }
    public int ReorderLevel { get; set; } = 10;
    public int TargetStockLevel { get; set; } = 50;
    public bool IsLowStock => IsStocked && AvailableQuantity <= ReorderLevel;
    public bool IsActive { get; set; }
    public DateTime? LastSyncedAtUtc { get; set; }
}

public class ProductCreateDto
{
    [StringLength(50, ErrorMessage = "Product SKU / Code cannot exceed 50 characters.")]
    public string? ProductId { get; set; }

    [Required(ErrorMessage = "Product name is required.")]
    [StringLength(200, MinimumLength = 2, ErrorMessage = "Product name must be between 2 and 200 characters.")]
    public string ProductName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please select a valid category.")]
    [StringLength(50, ErrorMessage = "Category code cannot exceed 50 characters.")]
    public string CategoryId { get; set; } = string.Empty;

    public string? SupplierId { get; set; }

    [StringLength(255, ErrorMessage = "Description cannot exceed 255 characters.")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Price is required.")]
    [Range(0.00, 9999999.99, ErrorMessage = "Price must be zero or positive.")]
    public decimal Price { get; set; }

    [Required(ErrorMessage = "Stock quantity is required.")]
    [Range(0, 100000, ErrorMessage = "Stock quantity must be zero or positive.")]
    public int StockQuantity { get; set; }

    [Range(0, 100000, ErrorMessage = "Reserved quantity must be zero or positive.")]
    public int ReservedQuantity { get; set; }

    [StringLength(20, ErrorMessage = "Unit of measure cannot exceed 20 characters.")]
    public string? UnitOfMeasure { get; set; } = "UN";

    [StringLength(50, ErrorMessage = "Warehouse code cannot exceed 50 characters.")]
    public string? WarehouseCode { get; set; } = "STORE1";

    public bool IsStocked { get; set; } = true;

    [Range(0, 100000, ErrorMessage = "Reorder level must be zero or positive.")]
    public int ReorderLevel { get; set; } = 10;

    [Range(1, 100000, ErrorMessage = "Target stock level must be at least 1.")]
    public int TargetStockLevel { get; set; } = 50;

    public bool IsActive { get; set; } = true;

    public IReadOnlyList<CategoryLookupDto> AvailableCategories { get; set; } = new List<CategoryLookupDto>();
    public IReadOnlyList<SupplierLookupDto> AvailableSuppliers { get; set; } = new List<SupplierLookupDto>();
}

public class ProductEditDto
{
    public string ProductId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Product name is required.")]
    [StringLength(200, MinimumLength = 2, ErrorMessage = "Product name must be between 2 and 200 characters.")]
    public string ProductName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please select a valid category.")]
    [StringLength(50, ErrorMessage = "Category code cannot exceed 50 characters.")]
    public string CategoryId { get; set; } = string.Empty;

    public string? SupplierId { get; set; }
    public string? SupplierName { get; set; }

    [StringLength(255, ErrorMessage = "Description cannot exceed 255 characters.")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Price is required.")]
    [Range(0.00, 9999999.99, ErrorMessage = "Price must be zero or positive.")]
    public decimal Price { get; set; }

    [Required(ErrorMessage = "Stock quantity is required.")]
    [Range(0, 100000, ErrorMessage = "Stock quantity must be zero or positive.")]
    public int StockQuantity { get; set; }

    [Range(0, 100000, ErrorMessage = "Reserved quantity must be zero or positive.")]
    public int ReservedQuantity { get; set; }

    [StringLength(20, ErrorMessage = "Unit of measure cannot exceed 20 characters.")]
    public string? UnitOfMeasure { get; set; }

    [StringLength(50, ErrorMessage = "Warehouse code cannot exceed 50 characters.")]
    public string? WarehouseCode { get; set; }

    public bool IsStocked { get; set; } = true;

    [Range(0, 100000, ErrorMessage = "Reorder level must be zero or positive.")]
    public int ReorderLevel { get; set; } = 10;

    [Range(1, 100000, ErrorMessage = "Target stock level must be at least 1.")]
    public int TargetStockLevel { get; set; } = 50;

    public bool IsActive { get; set; }
    public DateTime? LastSyncedAtUtc { get; set; }

    public IReadOnlyList<CategoryLookupDto> AvailableCategories { get; set; } = new List<CategoryLookupDto>();
    public IReadOnlyList<SupplierLookupDto> AvailableSuppliers { get; set; } = new List<SupplierLookupDto>();
}

public class ProductDetailsDto
{
    public string ProductId { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string CategoryId { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string? SupplierId { get; set; }
    public string? SupplierName { get; set; }
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
    public int ReservedQuantity { get; set; }
    public int AvailableQuantity => Math.Max(0, StockQuantity - ReservedQuantity);
    public string? UnitOfMeasure { get; set; }
    public string? WarehouseCode { get; set; }
    public bool IsStocked { get; set; }
    public int ReorderLevel { get; set; } = 10;
    public int TargetStockLevel { get; set; } = 50;
    public bool IsLowStock => IsStocked && AvailableQuantity <= ReorderLevel;
    public bool IsActive { get; set; }
    public DateTime? LastSyncedAtUtc { get; set; }
    public int TotalSoldUnits { get; set; }
    public decimal TotalRevenue { get; set; }
}

public record ProductLookupDto(
    string ProductId,
    string ProductName,
    decimal Price,
    int StockQuantity,
    string CategoryName,
    string? SupplierName = null,
    string? UnitOfMeasure = null,
    string? WarehouseCode = null);

public record TopSellingProductDto(
    string ProductId,
    string ProductName,
    string CategoryName,
    int UnitsSold,
    decimal TotalRevenue,
    string? SupplierId = null,
    string? SupplierName = null);
