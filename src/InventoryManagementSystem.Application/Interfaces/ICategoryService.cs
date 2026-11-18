using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Domain.Common;

namespace InventoryManagementSystem.Application.Interfaces;

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryListDto>> GetAllAsync(bool includeInactive = true);
    Task<IReadOnlyList<CategoryListDto>> SearchAsync(string searchTerm, bool includeInactive = true);
    Task<CategoryEditDto?> GetForEditAsync(string id);
    Task<IReadOnlyList<CategoryLookupDto>> GetActiveLookupAsync();
    Task<Result<string>> CreateAsync(CategoryCreateDto model);
    Task<Result> UpdateAsync(CategoryEditDto model);
    Task<Result> SoftDeleteAsync(string id);
    Task<Result> ReactivateAsync(string id);
    Task<Result<int>> SyncCategoriesFromErpAsync(CancellationToken cancellationToken = default);
}
