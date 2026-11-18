using System.Collections.Generic;
using System.Threading.Tasks;
using InventoryManagementSystem.Domain.Entities;

namespace InventoryManagementSystem.Application.Interfaces;

public interface IPurchaseOrderRepository : IGenericRepository<PurchaseOrder>
{
    Task<IReadOnlyList<PurchaseOrder>> GetAllWithDetailsAsync(
        string? searchTerm = null,
        string? status = null,
        string? supplierId = null,
        string? warehouseCode = null);

    Task<PurchaseOrder?> GetWithLinesByOrderNumberAsync(long orderNumber);

    Task<bool> ExistsAsync(long orderNumber);

    Task<long> GetNextLocalOrderNumberAsync();
}
