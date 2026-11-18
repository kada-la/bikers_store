using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Application.Interfaces;

namespace Stores.MVC.Controllers;

public class ProductsController : Controller
{
    private readonly IProductService _productService;
    private readonly ICategoryService _categoryService;
    private readonly ISupplierService _supplierService;

    public ProductsController(
        IProductService productService,
        ICategoryService categoryService,
        ISupplierService supplierService)
    {
        _productService = productService ?? throw new ArgumentNullException(nameof(productService));
        _categoryService = categoryService ?? throw new ArgumentNullException(nameof(categoryService));
        _supplierService = supplierService ?? throw new ArgumentNullException(nameof(supplierService));
    }

    public async Task<IActionResult> Index(
        string? searchTerm,
        string? categoryId,
        bool includeInactive = true,
        string? warehouseCode = null,
        bool? onlyStocked = null)
    {
        ViewData["CurrentSearch"] = searchTerm;
        ViewData["SelectedCategory"] = categoryId;
        ViewData["IncludeInactive"] = includeInactive;
        ViewData["WarehouseCode"] = warehouseCode;
        ViewData["OnlyStocked"] = onlyStocked;
        ViewBag.Categories = await _categoryService.GetActiveLookupAsync();

        var products = await _productService.SearchAndFilterAsync(searchTerm, categoryId, includeInactive, warehouseCode, onlyStocked);
        return View(products);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SyncFromErp(
        string? warehouseCode = null,
        bool onlyStocked = false,
        CancellationToken cancellationToken = default)
    {
        var result = await _productService.SyncCatalogFromErpAsync(warehouseCode, onlyStocked, cancellationToken);
        if (result.IsFailure)
        {
            TempData["Error"] = $"Unit4 ERP catalog sync failed: {result.ErrorMessage}";
        }
        else
        {
            TempData["Success"] = result.Value!.Message;
        }

        return RedirectToAction(nameof(Index), new { warehouseCode, onlyStocked = onlyStocked ? true : (bool?)null });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SyncProduct(string id, CancellationToken cancellationToken = default)
    {
        var result = await _productService.SyncProductByIdFromErpAsync(id, cancellationToken);
        if (result.IsFailure)
        {
            TempData["Error"] = $"Failed to refresh '{id}' from Unit4 ERP: {result.ErrorMessage}";
        }
        else
        {
            TempData["Success"] = $"Product '{result.Value!.ProductName}' (#{id}) synchronized from Unit4 ERP!";
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Details(string id)
    {
        var model = await _productService.GetDetailsAsync(id);
        if (model == null)
        {
            TempData["Error"] = "Product not found.";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    public async Task<IActionResult> Create()
    {
        var model = new ProductCreateDto
        {
            AvailableCategories = await _categoryService.GetActiveLookupAsync(),
            AvailableSuppliers = await _supplierService.GetLookupAsync()
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductCreateDto model)
    {
        if (!ModelState.IsValid)
        {
            model.AvailableCategories = await _categoryService.GetActiveLookupAsync();
            model.AvailableSuppliers = await _supplierService.GetLookupAsync();
            return View(model);
        }

        var result = await _productService.CreateAsync(model);
        if (result.IsFailure)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            model.AvailableCategories = await _categoryService.GetActiveLookupAsync();
            model.AvailableSuppliers = await _supplierService.GetLookupAsync();
            return View(model);
        }

        TempData["Success"] = $"Product '{model.ProductName}' ({result.Value}) added successfully!";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(string id)
    {
        var model = await _productService.GetForEditAsync(id);
        if (model == null)
        {
            TempData["Error"] = "Product not found.";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(ProductEditDto model)
    {
        if (!ModelState.IsValid)
        {
            model.AvailableCategories = await _categoryService.GetActiveLookupAsync();
            model.AvailableSuppliers = await _supplierService.GetLookupAsync();
            return View(model);
        }

        var result = await _productService.UpdateAsync(model);
        if (result.IsFailure)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            model.AvailableCategories = await _categoryService.GetActiveLookupAsync();
            model.AvailableSuppliers = await _supplierService.GetLookupAsync();
            return View(model);
        }

        TempData["Success"] = $"Product '{model.ProductName}' updated successfully!";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(string id)
    {
        var model = await _productService.GetDetailsAsync(id);
        if (model == null)
        {
            TempData["Error"] = "Product not found.";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        var result = await _productService.SoftDeleteAsync(id);
        if (result.IsFailure)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = "Product deactivated successfully (Soft Deleted).";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reactivate(string id)
    {
        var result = await _productService.ReactivateAsync(id);
        if (result.IsFailure)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = "Product reactivated successfully!";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> GetProductDetails(string id)
    {
        var lookup = await _productService.GetProductLookupByIdAsync(id);
        if (lookup == null)
            return NotFound(new { message = "Product not found." });

        return Json(new
        {
            productId = lookup.ProductId,
            productName = lookup.ProductName,
            price = lookup.Price,
            stockQuantity = lookup.StockQuantity,
            categoryName = lookup.CategoryName
        });
    }
}
