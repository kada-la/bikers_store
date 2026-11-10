using System.Threading.Tasks;
using InventoryManagementSystem.Application.DTOs;

namespace InventoryManagementSystem.Application.Interfaces;

public interface IReportService
{
    Task<DashboardDto> GetDashboardDataAsync();
    Task<ReportsHubDto> GetReportsHubDataAsync();
}
