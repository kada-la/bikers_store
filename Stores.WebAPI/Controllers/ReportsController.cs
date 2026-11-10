using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Application.Interfaces;

namespace Stores.WebAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class ReportsController(IReportService reportService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(ReportsHubDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ReportsHubDto>> GetReports()
    {
        return Ok(await reportService.GetReportsHubDataAsync());
    }

    [HttpGet("export/{type}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportCsv(string type)
    {
        var data = await reportService.GetReportsHubDataAsync();
        var csv = new StringBuilder();

        switch (type.ToLowerInvariant())
        {
            case "categories":
                csv.AppendLine("Category Name,Line Items Sold,Units Sold,Total Revenue (KES)");
                foreach (var item in data.CategoryRevenues)
                    csv.AppendLine($"{Escape(item.CategoryName)},{item.LineItemsSold},{item.UnitsSold},{item.TotalRevenue.ToString("F2", CultureInfo.InvariantCulture)}");
                break;
            case "customers":
                csv.AppendLine("Customer ID,Customer Name,City,Country,Transactions,Total Spend (KES)");
                foreach (var item in data.TopCustomers)
                    csv.AppendLine($"{item.CustomerId},{Escape(item.CustomerName)},{Escape(item.City)},{Escape(item.Country)},{item.TransactionCount},{item.TotalSpend.ToString("F2", CultureInfo.InvariantCulture)}");
                break;
            case "counties":
                csv.AppendLine("County,Transactions,Total Revenue (KES),Avg Line Value (KES)");
                foreach (var item in data.CountySales)
                    csv.AppendLine($"{Escape(item.County)},{item.TransactionCount},{item.TotalRevenue.ToString("F2", CultureInfo.InvariantCulture)},{item.AvgLineValue.ToString("F2", CultureInfo.InvariantCulture)}");
                break;
            case "topproducts":
                csv.AppendLine("Product ID,Product Name,Category,Units Sold,Total Revenue (KES)");
                foreach (var item in data.TopSellingProducts)
                    csv.AppendLine($"{item.ProductId},{Escape(item.ProductName)},{Escape(item.CategoryName)},{item.UnitsSold},{item.TotalRevenue.ToString("F2", CultureInfo.InvariantCulture)}");
                break;
            case "summary":
                csv.AppendLine("Sale ID,Customer Name,Product Name,Quantity,Total Amount (KES)");
                foreach (var item in data.SalesSummaries)
                    csv.AppendLine($"{item.SaleId},{Escape(item.CustomerName)},{Escape(item.ProductName)},{item.Quantity},{(item.TotalSaleAmount ?? 0).ToString("F2", CultureInfo.InvariantCulture)}");
                break;
            default:
                return BadRequest(new { message = $"Unsupported report export type '{type}'." });
        }

        var fileName = $"{type}_{DateTime.UtcNow:yyyyMMdd}.csv";
        return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray(), "text/csv; charset=utf-8", fileName);
    }

    private static string Escape(string? value) => $"\"{(value ?? string.Empty).Replace("\"", "\"\"")}\"";
}
