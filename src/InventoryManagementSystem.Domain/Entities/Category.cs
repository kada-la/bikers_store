using System;
using System.Collections.Generic;

namespace InventoryManagementSystem.Domain.Entities;

public partial class Category
{
    public string CategoryId { get; set; } = string.Empty;

    public string CategoryName { get; set; } = null!;

    public string? Description { get; set; }

    public bool IsActive { get; set; }

    public DateTime? LastSyncedAtUtc { get; set; }

    // Navigation property for the related products
    public virtual ICollection<Product> Products { get; set; } = new List<Product>();
}
