using System.ComponentModel.DataAnnotations;

namespace InventoryManagementSystem.Application.DTOs;

public class CategoryListDto
{
    public string CategoryId { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public int ProductCount { get; set; }
    public DateTime? LastSyncedAtUtc { get; set; }
}

public class CategoryCreateDto
{
    [StringLength(50, ErrorMessage = "Category code cannot exceed 50 characters.")]
    public string? CategoryId { get; set; }

    [Required(ErrorMessage = "Category name is required.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Category name must be between 2 and 100 characters.")]
    public string CategoryName { get; set; } = string.Empty;

    [StringLength(255, ErrorMessage = "Description cannot exceed 255 characters.")]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;
}

public class CategoryEditDto
{
    public string CategoryId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Category name is required.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Category name must be between 2 and 100 characters.")]
    public string CategoryName { get; set; } = string.Empty;

    [StringLength(255, ErrorMessage = "Description cannot exceed 255 characters.")]
    public string? Description { get; set; }

    public bool IsActive { get; set; }
    public DateTime? LastSyncedAtUtc { get; set; }
}

public record CategoryRevenueDto(string CategoryName, int LineItemsSold, int UnitsSold, decimal TotalRevenue);
public record CategoryLookupDto(string CategoryId, string CategoryName);
