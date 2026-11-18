using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Application.Interfaces;
using InventoryManagementSystem.Domain.Common;
using InventoryManagementSystem.Domain.Entities;

namespace InventoryManagementSystem.Application.Services;

public class CategoryService : ICategoryService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUnit4CatalogClient _catalogClient;

    public CategoryService(IUnitOfWork unitOfWork, IUnit4CatalogClient catalogClient)
    {
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _catalogClient = catalogClient ?? throw new ArgumentNullException(nameof(catalogClient));
    }

    public async Task<IReadOnlyList<CategoryListDto>> GetAllAsync(bool includeInactive = true)
    {
        var categories = includeInactive
            ? await _unitOfWork.Categories.GetAllAsync()
            : await _unitOfWork.Categories.GetActiveCategoriesAsync();

        return categories.Select(c => new CategoryListDto
        {
            CategoryId = c.CategoryId,
            CategoryName = c.CategoryName,
            Description = c.Description,
            IsActive = c.IsActive,
            ProductCount = c.Products?.Count ?? 0,
            LastSyncedAtUtc = c.LastSyncedAtUtc
        }).OrderBy(c => c.CategoryName).ToList();
    }

    public async Task<IReadOnlyList<CategoryListDto>> SearchAsync(string searchTerm, bool includeInactive = true)
    {
        if (string.IsNullOrWhiteSpace(searchTerm))
            return await GetAllAsync(includeInactive);

        var categories = await _unitOfWork.Categories.SearchCategoriesAsync(searchTerm.Trim(), includeInactive);

        return categories.Select(c => new CategoryListDto
        {
            CategoryId = c.CategoryId,
            CategoryName = c.CategoryName,
            Description = c.Description,
            IsActive = c.IsActive,
            ProductCount = c.Products?.Count ?? 0,
            LastSyncedAtUtc = c.LastSyncedAtUtc
        }).OrderBy(c => c.CategoryName).ToList();
    }

    public async Task<CategoryEditDto?> GetForEditAsync(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;

        var category = await _unitOfWork.Categories.GetByIdAsync(id.Trim());
        if (category == null) return null;

        return new CategoryEditDto
        {
            CategoryId = category.CategoryId,
            CategoryName = category.CategoryName,
            Description = category.Description,
            IsActive = category.IsActive,
            LastSyncedAtUtc = category.LastSyncedAtUtc
        };
    }

    public async Task<IReadOnlyList<CategoryLookupDto>> GetActiveLookupAsync()
    {
        var active = await _unitOfWork.Categories.GetActiveCategoriesAsync();
        return active
            .OrderBy(c => c.CategoryName)
            .Select(c => new CategoryLookupDto(c.CategoryId, c.CategoryName))
            .ToList();
    }

    public async Task<Result<string>> CreateAsync(CategoryCreateDto model)
    {
        if (model == null)
            return Result.Failure<string>("Invalid category data.");

        var trimmedName = model.CategoryName.Trim();
        var nameExists = await _unitOfWork.Categories.ExistsAsync(c => c.CategoryName.ToLower() == trimmedName.ToLower());
        if (nameExists)
            return Result.Failure<string>($"Category '{trimmedName}' already exists.");

        var code = string.IsNullOrWhiteSpace(model.CategoryId)
            ? await GenerateUniqueCodeAsync(trimmedName)
            : model.CategoryId.Trim().ToUpperInvariant();

        if (code.Length > 50)
        {
            return Result.Failure<string>("Category code cannot exceed 50 characters.");
        }

        var idExists = await _unitOfWork.Categories.ExistsAsync(c => c.CategoryId == code);
        if (idExists)
            return Result.Failure<string>($"Category code '{code}' already exists.");

        var category = new Category
        {
            CategoryId = code,
            CategoryName = trimmedName,
            Description = model.Description?.Trim(),
            IsActive = model.IsActive
        };

        await _unitOfWork.Categories.AddAsync(category);
        await _unitOfWork.CompleteAsync();

        return Result.Success(category.CategoryId);
    }

    public async Task<Result> UpdateAsync(CategoryEditDto model)
    {
        if (model == null || string.IsNullOrWhiteSpace(model.CategoryId))
            return Result.Failure("Invalid category data.");

        var category = await _unitOfWork.Categories.GetByIdAsync(model.CategoryId.Trim());
        if (category == null)
            return Result.Failure("Category not found.");

        var trimmedName = model.CategoryName.Trim();
        var duplicate = await _unitOfWork.Categories.ExistsAsync(c =>
            c.CategoryId != model.CategoryId && c.CategoryName.ToLower() == trimmedName.ToLower());

        if (duplicate)
            return Result.Failure($"Another category with name '{trimmedName}' already exists.");

        category.CategoryName = trimmedName;
        category.Description = model.Description?.Trim();
        category.IsActive = model.IsActive;

        _unitOfWork.Categories.Update(category);
        await _unitOfWork.CompleteAsync();

        return Result.Success();
    }

    public async Task<Result> SoftDeleteAsync(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return Result.Failure("Category code is required.");

        var category = await _unitOfWork.Categories.GetByIdAsync(id.Trim());
        if (category == null)
            return Result.Failure("Category not found.");

        if (!category.IsActive)
            return Result.Failure("Category is already deactivated.");

        category.IsActive = false;
        _unitOfWork.Categories.Update(category);
        await _unitOfWork.CompleteAsync();

        return Result.Success();
    }

    public async Task<Result> ReactivateAsync(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return Result.Failure("Category code is required.");

        var category = await _unitOfWork.Categories.GetByIdAsync(id.Trim());
        if (category == null)
            return Result.Failure("Category not found.");

        category.IsActive = true;
        _unitOfWork.Categories.Update(category);
        await _unitOfWork.CompleteAsync();

        return Result.Success();
    }

    public async Task<Result<int>> SyncCategoriesFromErpAsync(CancellationToken cancellationToken = default)
    {
        var erpGroupsResult = await _catalogClient.GetProductGroupsAsync(cancellationToken);
        if (erpGroupsResult.IsFailure)
        {
            return Result<int>.Failure(erpGroupsResult.ErrorMessage ?? "Failed to fetch product groups from Unit4 ERP.", erpGroupsResult.ErrorCode);
        }

        var existing = await _unitOfWork.Categories.GetAllAsync();
        var map = new Dictionary<string, Category>(StringComparer.OrdinalIgnoreCase);
        foreach (var cat in existing)
        {
            map[cat.CategoryId] = cat;
        }

        var now = DateTime.UtcNow;
        var syncedCount = 0;

        foreach (var group in erpGroupsResult.Value!
            .Where(g => !string.IsNullOrWhiteSpace(g.ProductGroup))
            .GroupBy(g => g.ProductGroup!.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First()))
        {
            var code = Truncate(group.ProductGroup!.Trim(), 50);
            var name = Truncate(string.IsNullOrWhiteSpace(group.Description) ? code : group.Description.Trim(), 100);
            var isActive = string.IsNullOrWhiteSpace(group.Status) ||
                           string.Equals(group.Status.Trim(), "N", StringComparison.OrdinalIgnoreCase);
            var accountMeta = BuildAccountMetadata(group);

            if (map.TryGetValue(code, out var local))
            {
                local.Products.Clear();
                local.CategoryName = name;
                if (!string.IsNullOrWhiteSpace(accountMeta))
                {
                    local.Description = accountMeta;
                }
                local.IsActive = isActive;
                local.LastSyncedAtUtc = now;

                _unitOfWork.Categories.Update(local);
            }
            else
            {
                var created = new Category
                {
                    CategoryId = code,
                    CategoryName = name,
                    Description = accountMeta,
                    IsActive = isActive,
                    LastSyncedAtUtc = now
                };
                map[code] = created;
                await _unitOfWork.Categories.AddAsync(created);
            }

            syncedCount++;
        }

        await _unitOfWork.CompleteAsync(cancellationToken);
        return Result.Success(syncedCount);
    }

    private async Task<string> GenerateUniqueCodeAsync(string categoryName)
    {
        var sb = new StringBuilder();
        foreach (var ch in categoryName.ToUpperInvariant())
        {
            if (char.IsLetterOrDigit(ch))
                sb.Append(ch);
            else if (ch == ' ' || ch == '-' || ch == '_')
                sb.Append('_');
        }

        var baseCode = sb.ToString().Trim('_');
        if (string.IsNullOrWhiteSpace(baseCode))
            baseCode = "CAT";
        if (baseCode.Length > 40)
            baseCode = baseCode[..40];

        var candidate = baseCode;
        var suffix = 1;
        while (await _unitOfWork.Categories.ExistsAsync(c => c.CategoryId == candidate))
        {
            candidate = $"{baseCode}_{suffix++}";
        }

        return candidate;
    }

    private static string? BuildAccountMetadata(Unit4ProductGroupInfoDto group)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(group.CostAccount))
            parts.Add($"Cost: {group.CostAccount.Trim()}");
        if (!string.IsNullOrWhiteSpace(group.InventoryAccount))
            parts.Add($"Inv: {group.InventoryAccount.Trim()}");
        if (!string.IsNullOrWhiteSpace(group.SaleAccount))
            parts.Add($"Sale: {group.SaleAccount.Trim()}");

        return parts.Count > 0 ? Truncate(string.Join(" | ", parts), 255) : null;
    }

    private static string Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength];
}
