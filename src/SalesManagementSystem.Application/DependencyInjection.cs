using Microsoft.Extensions.DependencyInjection;
using SalesManagementSystem.Application.Interfaces;
using SalesManagementSystem.Application.Services;

namespace SalesManagementSystem.Application;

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
        services.AddScoped<IUnit4SessionContext, SalesManagementSystem.Application.Common.Unit4SessionContext>();
        services.AddScoped<IUnit4AuthService, Unit4AuthService>();

        return services;
    }
}
