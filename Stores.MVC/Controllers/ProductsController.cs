using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using InventoryManagementSystem.Application.Interfaces;
using InventoryManagementSystem.Application.DTOs;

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

    public async Task<IActionResult> Index(string? searchTerm, int? categoryId, bool includeInactive = true)
    {
        ViewData["CurrentSearch"] = searchTerm;
        ViewData["SelectedCategory"] = categoryId;
        ViewData["IncludeInactive"] = includeInactive;
        ViewBag.Categories = await _categoryService.GetActiveLookupAsync();

        var products = await _productService.SearchAndFilterAsync(searchTerm, categoryId, includeInactive);
        return View(products);
    }

    public async Task<IActionResult> Details(int id)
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

        TempData["Success"] = $"Product '{model.ProductName}' added successfully!";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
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

    public async Task<IActionResult> Delete(int id)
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
    public async Task<IActionResult> DeleteConfirmed(int id)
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
    public async Task<IActionResult> Reactivate(int id)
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

    // AJAX Endpoint for live pricing & stock during sale creation
    [HttpGet]
    public async Task<IActionResult> GetProductDetails(int id)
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
