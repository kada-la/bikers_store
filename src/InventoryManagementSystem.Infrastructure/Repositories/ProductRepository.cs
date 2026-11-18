using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using InventoryManagementSystem.Application.Interfaces;
using InventoryManagementSystem.Domain.Entities;
using InventoryManagementSystem.Infrastructure.Persistence;

namespace InventoryManagementSystem.Infrastructure.Repositories;

public class ProductRepository : GenericRepository<Product>, IProductRepository
{
    public ProductRepository(SalesDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<Product>> GetAllWithCategoryAsync(bool includeInactive = false)
    {
        var query = _dbSet
            .Include(p => p.Category)
            .Include(p => p.Supplier)
            .AsQueryable();

        if (!includeInactive)
        {
            query = query.Where(p => p.IsActive);
        }

        return await query.AsNoTracking().ToListAsync();
    }

    public async Task<IReadOnlyList<Product>> GetByCategoryIdAsync(string categoryId, bool includeInactive = false)
    {
        var query = _dbSet
            .Include(p => p.Category)
            .Include(p => p.Supplier)
            .Where(p => p.CategoryId == categoryId);

        if (!includeInactive)
        {
            query = query.Where(p => p.IsActive);
        }

        return await query.AsNoTracking().ToListAsync();
    }

    public async Task<IReadOnlyList<Product>> SearchProductsAsync(
        string? searchTerm,
        string? categoryId = null,
        bool includeInactive = false,
        string? warehouseCode = null,
        bool? onlyStocked = null)
    {
        var query = _dbSet
            .Include(p => p.Category)
            .Include(p => p.Supplier)
            .AsQueryable();

        if (!includeInactive)
        {
            query = query.Where(p => p.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(categoryId))
        {
            var trimmedCat = categoryId.Trim();
            query = query.Where(p => p.CategoryId == trimmedCat);
        }

        if (!string.IsNullOrWhiteSpace(warehouseCode))
        {
            var trimmedWarehouse = warehouseCode.Trim();
            query = query.Where(p => p.WarehouseCode == trimmedWarehouse);
        }

        if (onlyStocked == true)
        {
            query = query.Where(p => p.IsStocked);
        }

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();
            query = query.Where(p => p.ProductId.Contains(term) ||
                                    p.ProductName.Contains(term) ||
                                    (p.Description != null && p.Description.Contains(term)) ||
                                    (p.Supplier != null && p.Supplier.SupplierName.Contains(term)));
        }

        return await query.AsNoTracking().ToListAsync();
    }

    public async Task<Product?> GetWithCategoryByIdAsync(string id)
    {
        return await _dbSet
            .Include(p => p.Category)
            .Include(p => p.Supplier)
            .Include(p => p.SaleItems)
            .FirstOrDefaultAsync(p => p.ProductId == id);
    }

    public async Task<bool> HasSalesAsync(string productId)
    {
        return await _context.SaleItems.AnyAsync(si => si.ProductId == productId);
    }
}
