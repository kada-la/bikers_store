using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using SalesManagementSystem.Application.Interfaces;

namespace BikeStoreSales.Controllers;

public class ReportsController : Controller
{
    private readonly IReportService _reportService;

    public ReportsController(IReportService reportService)
    {
        _reportService = reportService ?? throw new ArgumentNullException(nameof(reportService));
    }

    public async Task<IActionResult> Index()
    {
        var model = await _reportService.GetReportsHubDataAsync();
        return View(model);
    }

    public async Task<IActionResult> Daily()
    {
        var model = await _reportService.GetReportsHubDataAsync();
        return View(model.DailySales);
    }

    public async Task<IActionResult> Monthly()
    {
        var model = await _reportService.GetReportsHubDataAsync();
        return View(model.MonthlySales);
    }

    public async Task<IActionResult> TopProducts()
    {
        var model = await _reportService.GetReportsHubDataAsync();
        return View(model.TopSellingProducts);
    }

    public async Task<IActionResult> CustomerSales()
    {
        var model = await _reportService.GetReportsHubDataAsync();
        return View(model.TopCustomers);
    }

    public async Task<IActionResult> CategoryRevenue()
    {
        var model = await _reportService.GetReportsHubDataAsync();
        return View(model.CategoryRevenues);
    }

    public async Task<IActionResult> CountySales()
    {
        var model = await _reportService.GetReportsHubDataAsync();
        return View(model.CountySales);
    }

    public async Task<IActionResult> ExportCsv(string type)
    {
        var data = await _reportService.GetReportsHubDataAsync();
        var sb = new StringBuilder();

        switch (type?.ToLower())
        {
            case "categories":
                sb.AppendLine("Category Name,Line Items Sold,Units Sold,Total Revenue (KES)");
                foreach (var item in data.CategoryRevenues)
                {
                    sb.AppendLine($"\"{item.CategoryName}\",{item.LineItemsSold},{item.UnitsSold},{item.TotalRevenue:F2}");
                }
                return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"CategoryRevenue_{DateTime.Now:yyyyMMdd}.csv");

            case "customers":
                sb.AppendLine("Customer ID,Customer Name,City,Country,Transactions,Total Spend (KES)");
                foreach (var item in data.TopCustomers)
                {
                    sb.AppendLine($"{item.CustomerId},\"{item.CustomerName}\",\"{item.City}\",\"{item.Country}\",{item.TransactionCount},{item.TotalSpend:F2}");
                }
                return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"TopCustomers_{DateTime.Now:yyyyMMdd}.csv");

            case "counties":
                sb.AppendLine("County,Transactions,Total Revenue (KES),Avg Line Value (KES)");
                foreach (var item in data.CountySales)
                {
                    sb.AppendLine($"\"{item.County}\",{item.TransactionCount},{item.TotalRevenue:F2},{item.AvgLineValue:F2}");
                }
                return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"CountySales_{DateTime.Now:yyyyMMdd}.csv");

            case "topproducts":
                sb.AppendLine("Product ID,Product Name,Category,Units Sold,Total Revenue (KES)");
                foreach (var item in data.TopSellingProducts)
                {
                    sb.AppendLine($"{item.ProductId},\"{item.ProductName}\",\"{item.CategoryName}\",{item.UnitsSold},{item.TotalRevenue:F2}");
                }
                return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"TopProducts_{DateTime.Now:yyyyMMdd}.csv");

            default:
                sb.AppendLine("Sale ID,Customer Name,Product Name,Quantity,Total Amount (KES)");
                foreach (var item in data.SalesSummaries)
                {
                    sb.AppendLine($"{item.SaleId},\"{item.CustomerName}\",\"{item.ProductName}\",{item.Quantity},{(item.TotalSaleAmount ?? 0):F2}");
                }
                return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"SalesSummary_{DateTime.Now:yyyyMMdd}.csv");
        }
    }
}
