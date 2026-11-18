using InventoryManagementSystem.Domain.Entities;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace InventoryManagementSystem.Application.Interfaces;

public interface IProductRepository : IGenericRepository<Product>
{
    Task<IReadOnlyList<Product>> GetAllWithCategoryAsync(bool includeInactive = false);
    Task<IReadOnlyList<Product>> GetByCategoryIdAsync(string categoryId, bool includeInactive = false);
    Task<IReadOnlyList<Product>> SearchProductsAsync(
        string? searchTerm,
        string? categoryId = null,
        bool includeInactive = false,
        string? warehouseCode = null,
        bool? onlyStocked = null);
    Task<Product?> GetWithCategoryByIdAsync(string id);
    Task<bool> HasSalesAsync(string productId);
}
