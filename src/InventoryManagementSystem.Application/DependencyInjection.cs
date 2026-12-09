using Microsoft.Extensions.DependencyInjection;
using InventoryManagementSystem.Application.Common;
using InventoryManagementSystem.Application.Interfaces;
using InventoryManagementSystem.Application.Services;

namespace InventoryManagementSystem.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<ISaleService, SaleService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<ISupplierService, SupplierService>();
        services.AddScoped<IPurchaseOrderService, PurchaseOrderService>();
        services.AddScoped<IUnit4SessionContext, Unit4SessionContext>();
        services.AddScoped<IUnit4AuthService, Unit4AuthService>();

        return services;
    }
}
