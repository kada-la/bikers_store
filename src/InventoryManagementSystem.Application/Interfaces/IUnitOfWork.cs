using System;
using System.Threading;
using System.Threading.Tasks;

namespace InventoryManagementSystem.Application.Interfaces;

public interface IUnitOfWork : IDisposable
{
	ICategoryRepository Categories { get; }
	ICustomerRepository Customers { get; }
	IProductRepository Products { get; }
	ISaleRepository Sales { get; }
	IReportRepository Reports { get; }
	ISupplierRepository Suppliers { get; }
	IPurchaseOrderRepository PurchaseOrders { get; }

	Task<int> CompleteAsync(CancellationToken cancellationToken = default);
	Task BeginTransactionAsync();
	Task CommitTransactionAsync();
	Task RollbackTransactionAsync();
}
