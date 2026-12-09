using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using InventoryManagementSystem.Application.Common;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Application.Interfaces;

namespace Stores.MVC.Controllers;

public class SuppliersController : Controller
{
    private readonly ISupplierService _supplierService;
    private readonly IProductService _productService;

    public SuppliersController(ISupplierService supplierService, IProductService productService)
    {
        _supplierService = supplierService ?? throw new ArgumentNullException(nameof(supplierService));
        _productService = productService ?? throw new ArgumentNullException(nameof(productService));
    }

    // GET: Suppliers
    public async Task<IActionResult> Index(
        string? searchTerm,
        bool liveErp = false,
        int offset = 0,
        CancellationToken cancellationToken = default)
    {
        const int limit = 50;
        ViewData["CurrentSearch"] = searchTerm;
        ViewData["ShowingLive"] = liveErp;
        ViewData["Offset"] = offset;
        ViewData["Limit"] = limit;

        IReadOnlyList<SupplierListDto> suppliers;

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            suppliers = await _supplierService.SearchAsync(searchTerm, cancellationToken);
            ViewData["ShowingLive"] = false;
        }
        else if (liveErp)
        {
            var result = await _supplierService.GetAllAsync(liveErp: true, offset: offset, limit: limit, cancellationToken: cancellationToken);
            if (result.IsFailure)
            {
                ViewBag.ErrorMessage = $"Failed to query Unit4 ERP: {result.ErrorMessage}";
                suppliers = Array.Empty<SupplierListDto>();
            }
            else
            {
                suppliers = result.Value;
            }
        }
        else
        {
            var result = await _supplierService.GetAllAsync(liveErp: false, offset: 0, limit: limit, cancellationToken: cancellationToken);
            suppliers = result.IsSuccess ? result.Value : Array.Empty<SupplierListDto>();
        }

        return View(suppliers);
    }

    // GET: Suppliers/Details/{id}
    public async Task<IActionResult> Details(string id, bool fromErp = false, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(id))
            return BadRequest();

        var result = await _supplierService.GetByIdAsync(id, fromErp, cancellationToken);
        if (result.IsFailure)
        {
            ViewBag.ErrorMessage = result.ErrorMessage;
            ViewBag.SupplierId = id;
            return View((SupplierDetailsDto?)null);
        }

        var supplier = result.Value;
        if (supplier == null)
        {
            ViewBag.SupplierId = id;
            return View((SupplierDetailsDto?)null);
        }

        // Load available products for the "Assign Product" modal
        var allProducts = await _productService.SearchAndFilterAsync(string.Empty, null, includeInactive: true);
        var assignedProductIds = new HashSet<string>(supplier.Products.Select(p => p.ProductId), StringComparer.OrdinalIgnoreCase);
        ViewBag.AvailableProducts = allProducts.Where(p => !assignedProductIds.Contains(p.ProductId)).OrderBy(p => p.ProductName).ToList();

        return View(supplier);
    }

    // POST: Suppliers/RefreshFromErp/{id}
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RefreshFromErp(string id, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(id))
            return BadRequest();

        var result = await _supplierService.GetByIdAsync(id, fromErp: true, cancellationToken);
        if (result.IsFailure)
        {
            TempData["Error"] = $"Failed to refresh from Unit4 ERP: {result.ErrorMessage}";
        }
        else
        {
            TempData["Success"] = $"Supplier '{result.Value?.SupplierName}' (#{id}) successfully refreshed from Unit4 ERP!";
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    // POST: Suppliers/Import
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Import(string supplierId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(supplierId))
        {
            TempData["Error"] = "Please provide a valid Unit4 Supplier ID.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _supplierService.GetByIdAsync(supplierId.Trim(), fromErp: true, cancellationToken);
        if (result.IsFailure || result.Value == null)
        {
            TempData["Error"] = result.ErrorMessage ?? $"Supplier with ID '{supplierId}' was not found in Unit4 ERP.";
            return RedirectToAction(nameof(Index));
        }

        TempData["Success"] = $"Supplier '{result.Value.SupplierName}' (#{result.Value.SupplierId}) successfully imported from Unit4 ERP!";
        return RedirectToAction(nameof(Details), new { id = result.Value.SupplierId });
    }

    // AJAX POST: Suppliers/ImportAjax
    [HttpPost]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> ImportAjax([FromBody] ImportSupplierRequest request, CancellationToken cancellationToken = default)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.SupplierId))
        {
            return Json(new { success = false, message = "Supplier ID is required." });
        }

        var result = await _supplierService.GetByIdAsync(request.SupplierId.Trim(), fromErp: true, cancellationToken);
        if (result.IsFailure || result.Value == null)
        {
            return Json(new { success = false, message = result.ErrorMessage ?? $"Supplier with ID '{request.SupplierId}' was not found in Unit4 ERP." });
        }

        return Json(new
        {
            success = true,
            supplierId = result.Value.SupplierId,
            supplierName = result.Value.SupplierName,
            email = result.Value.Email,
            city = result.Value.City,
            country = result.Value.Country
        });
    }

    // GET: Suppliers/Create
    public async Task<IActionResult> Create(CancellationToken cancellationToken = default)
    {
        await PopulateSupplierGroupsAsync(cancellationToken);
        var model = new CreateSupplierDto
        {
            SupplierGroupId = "CM",
            PaymentMethod = "IE",
            Country = "Kenya",
            Currency = "USD",
            PaymentTerms = "30"
        };
        return View(model);
    }

    // POST: Suppliers/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateSupplierDto dto, CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
        {
            await PopulateSupplierGroupsAsync(cancellationToken);
            return View(dto);
        }

        var result = await _supplierService.CreateAsync(dto, cancellationToken);
        if (result.IsFailure)
        {
            ModelState.AddModelError(string.Empty, $"Unit4 ERP Error: {result.ErrorMessage}");
            await PopulateSupplierGroupsAsync(cancellationToken);
            return View(dto);
        }

        TempData["Success"] = $"Supplier '{result.Value.SupplierName}' (#{result.Value.SupplierId}) created successfully in Unit4 ERP!";
        return RedirectToAction(nameof(Details), new { id = result.Value.SupplierId });
    }

    private async Task PopulateSupplierGroupsAsync(CancellationToken cancellationToken)
    {
        var groupsResult = await _supplierService.GetSupplierGroupsAsync(cancellationToken);
        if (groupsResult.IsSuccess)
        {
            ViewBag.SupplierGroups = groupsResult.Value;
        }
        else
        {
            ViewBag.SupplierGroups = Array.Empty<CodeDescriptionOption>();
            TempData["Error"] = $"Could not load supplier groups from Unit4 ERP: {groupsResult.ErrorMessage}";
        }
    }

    // GET: Suppliers/Edit/{id}
    public async Task<IActionResult> Edit(string id, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(id))
            return BadRequest();

        var result = await _supplierService.GetByIdAsync(id, fromErp: false, cancellationToken);
        if (result.IsFailure || result.Value == null)
        {
            TempData["Error"] = "Supplier not found.";
            return RedirectToAction(nameof(Index));
        }

        var s = result.Value;
        var model = new UpdateSupplierDto
        {
            SupplierName = s.SupplierName,
            Email = s.Email,
            PhoneNumber = s.PhoneNumber,
            Address = s.Address,
            City = s.City,
            PostalCode = s.PostalCode,
            Country = s.Country,
            Status = s.IsActive ? "N" : "C"
        };

        ViewBag.SupplierId = s.SupplierId;
        ViewBag.SupplierName = s.SupplierName;
        return View(model);
    }

    // POST: Suppliers/Edit/{id}
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, UpdateSupplierDto dto, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(id))
            return BadRequest();

        if (!ModelState.IsValid)
        {
            ViewBag.SupplierId = id;
            ViewBag.SupplierName = dto.SupplierName;
            return View(dto);
        }

        var result = await _supplierService.UpdateAsync(id, dto, cancellationToken);
        if (result.IsFailure)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Failed to update supplier.");
            ViewBag.SupplierId = id;
            ViewBag.SupplierName = dto.SupplierName;
            return View(dto);
        }

        TempData["Success"] = "Supplier details updated successfully!";
        return RedirectToAction(nameof(Details), new { id });
    }

    // GET: Suppliers/Close/{id}
    public async Task<IActionResult> Close(string id, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(id))
            return BadRequest();

        var result = await _supplierService.GetByIdAsync(id, fromErp: false, cancellationToken);
        if (result.IsFailure || result.Value == null)
        {
            TempData["Error"] = "Supplier not found.";
            return RedirectToAction(nameof(Index));
        }

        return View(result.Value);
    }

    // POST: Suppliers/Close/{id}
    [HttpPost, ActionName("Close")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CloseConfirmed(string id, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(id))
            return BadRequest();

        var result = await _supplierService.CloseAsync(id, cancellationToken);
        if (result.IsFailure)
        {
            TempData["Error"] = $"Failed to close supplier: {result.ErrorMessage}";
            return RedirectToAction(nameof(Details), new { id });
        }

        TempData["Success"] = $"Supplier '{id}' closed in Unit4 ERP and marked inactive locally.";
        return RedirectToAction(nameof(Index));
    }

    // POST: Suppliers/AssignProduct
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignProduct(string supplierId, string productId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(supplierId) || string.IsNullOrWhiteSpace(productId))
        {
            TempData["Error"] = "Invalid supplier or product selection.";
            return RedirectToAction(nameof(Details), new { id = supplierId });
        }

        var result = await _supplierService.AssignProductAsync(supplierId, productId, cancellationToken);
        if (result.IsFailure)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = "Product successfully assigned to supplier!";
        }

        return RedirectToAction(nameof(Details), new { id = supplierId });
    }

    // POST: Suppliers/UnassignProduct
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UnassignProduct(string supplierId, string productId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(supplierId) || string.IsNullOrWhiteSpace(productId))
        {
            TempData["Error"] = "Invalid supplier or product selection.";
            return RedirectToAction(nameof(Details), new { id = supplierId });
        }

        var result = await _supplierService.UnassignProductAsync(supplierId, productId, cancellationToken);
        if (result.IsFailure)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = "Product successfully unassigned from supplier.";
        }

        return RedirectToAction(nameof(Details), new { id = supplierId });
    }

    public class ImportSupplierRequest
    {
        public string SupplierId { get; set; } = string.Empty;
    }
}
