using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Application.Interfaces;

namespace Stores.MVC.Controllers;

public class CategoriesController : Controller
{
    private readonly ICategoryService _categoryService;

    public CategoriesController(ICategoryService categoryService)
    {
        _categoryService = categoryService ?? throw new ArgumentNullException(nameof(categoryService));
    }

    public async Task<IActionResult> Index(string? searchTerm, bool includeInactive = true)
    {
        ViewData["CurrentSearch"] = searchTerm;
        ViewData["IncludeInactive"] = includeInactive;

        var categories = string.IsNullOrWhiteSpace(searchTerm)
            ? await _categoryService.GetAllAsync(includeInactive)
            : await _categoryService.SearchAsync(searchTerm, includeInactive);

        return View(categories);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SyncFromErp(CancellationToken cancellationToken = default)
    {
        var result = await _categoryService.SyncCategoriesFromErpAsync(cancellationToken);
        if (result.IsFailure)
        {
            TempData["Error"] = $"Unit4 ERP category sync failed: {result.ErrorMessage}";
        }
        else
        {
            TempData["Success"] = $"Synchronized {result.Value} product groups from Unit4 ERP!";
        }

        return RedirectToAction(nameof(Index));
    }

    public IActionResult Create()
    {
        return View(new CategoryCreateDto());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CategoryCreateDto model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await _categoryService.CreateAsync(model);
        if (result.IsFailure)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            return View(model);
        }

        TempData["Success"] = $"Category '{model.CategoryName}' ({result.Value}) created successfully!";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(string id)
    {
        var model = await _categoryService.GetForEditAsync(id);
        if (model == null)
        {
            TempData["Error"] = "Category not found.";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(CategoryEditDto model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await _categoryService.UpdateAsync(model);
        if (result.IsFailure)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            return View(model);
        }

        TempData["Success"] = $"Category '{model.CategoryName}' updated successfully!";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(string id)
    {
        var model = await _categoryService.GetForEditAsync(id);
        if (model == null)
        {
            TempData["Error"] = "Category not found.";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        var result = await _categoryService.SoftDeleteAsync(id);
        if (result.IsFailure)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = "Category deactivated successfully (Soft Deleted).";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reactivate(string id)
    {
        var result = await _categoryService.ReactivateAsync(id);
        if (result.IsFailure)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = "Category reactivated successfully!";
        }

        return RedirectToAction(nameof(Index));
    }
}
