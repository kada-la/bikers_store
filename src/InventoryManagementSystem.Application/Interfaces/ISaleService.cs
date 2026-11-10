using System.Collections.Generic;
using System.Threading.Tasks;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Domain.Common;

namespace InventoryManagementSystem.Application.Interfaces;

public interface ISaleService
{
    Task<IReadOnlyList<SaleListDto>> GetAllAsync();
    Task<SaleDetailsDto?> GetDetailsAsync(int id);
    Task<SaleCreateDto> PrepareCreateViewModelAsync();
    Task<Result<int>> CreateSaleAsync(SaleCreateDto model);
    Task<Result> DeleteSaleAsync(int id);
}
