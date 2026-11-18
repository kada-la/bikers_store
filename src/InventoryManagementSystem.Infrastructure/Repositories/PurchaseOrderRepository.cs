using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using InventoryManagementSystem.Application.Interfaces;
using InventoryManagementSystem.Domain.Entities;
using InventoryManagementSystem.Infrastructure.Persistence;

namespace InventoryManagementSystem.Infrastructure.Repositories;

public class PurchaseOrderRepository : GenericRepository<PurchaseOrder>, IPurchaseOrderRepository
{
    public PurchaseOrderRepository(SalesDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<PurchaseOrder>> GetAllWithDetailsAsync(
        string? searchTerm = null,
        string? status = null,
        string? supplierId = null,
        string? warehouseCode = null)
    {
        var query = _dbSet
            .Include(po => po.Supplier)
            .Include(po => po.Lines)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
        {
            var trimmedStatus = status.Trim();
            query = query.Where(po => po.OrderStatus == trimmedStatus);
        }

        if (!string.IsNullOrWhiteSpace(supplierId))
        {
            var trimmedSupplier = supplierId.Trim();
            query = query.Where(po => po.SupplierId == trimmedSupplier);
        }

        if (!string.IsNullOrWhiteSpace(warehouseCode))
        {
            var trimmedWarehouse = warehouseCode.Trim();
            query = query.Where(po =>
                po.WarehouseCode == trimmedWarehouse ||
                po.Lines.Any(l => l.WarehouseCode == trimmedWarehouse));
        }

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();
            query = query.Where(po =>
                po.OrderNumber.ToString().Contains(term) ||
                po.SupplierId.Contains(term) ||
                (po.Supplier != null && po.Supplier.SupplierName.Contains(term)) ||
                (po.RequestedBy != null && po.RequestedBy.Contains(term)) ||
                (po.ExternalReference != null && po.ExternalReference.Contains(term)) ||
                po.Lines.Any(l => l.ProductId.Contains(term) || l.ProductDescription.Contains(term)));
        }

        return await query
            .OrderByDescending(po => po.OrderDate)
            .ThenByDescending(po => po.OrderNumber)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<PurchaseOrder?> GetWithLinesByOrderNumberAsync(long orderNumber)
    {
        return await _dbSet
            .Include(po => po.Supplier)
            .Include(po => po.Lines)
            .FirstOrDefaultAsync(po => po.OrderNumber == orderNumber);
    }

    public async Task<bool> ExistsAsync(long orderNumber)
    {
        return await _dbSet.AnyAsync(po => po.OrderNumber == orderNumber);
    }

    public async Task<long> GetNextLocalOrderNumberAsync()
    {
        const long localSeedStart = 90_000_000L;
        var maxLocal = await _dbSet
            .Where(po => po.OrderNumber >= localSeedStart)
            .Select(po => (long?)po.OrderNumber)
            .MaxAsync();

        return (maxLocal ?? localSeedStart) + 1L;
    }
}
