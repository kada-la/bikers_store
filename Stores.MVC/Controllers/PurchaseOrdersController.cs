using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Application.Interfaces;

namespace Stores.MVC.Controllers;

public class PurchaseOrdersController : Controller
{
    private readonly IPurchaseOrderService _purchaseOrderService;
    private readonly ISupplierService _supplierService;

    public PurchaseOrdersController(
        IPurchaseOrderService purchaseOrderService,
        ISupplierService supplierService)
    {
        _purchaseOrderService = purchaseOrderService ?? throw new ArgumentNullException(nameof(purchaseOrderService));
        _supplierService = supplierService ?? throw new ArgumentNullException(nameof(supplierService));
    }

    public async Task<IActionResult> Index(
        string? searchTerm = null,
        string? status = null,
        string? supplierId = null,
        string? warehouseCode = null,
        string? reqWarehouse = "STORE1",
        string tab = "orders",
        CancellationToken cancellationToken = default)
    {
        ViewData["SearchTerm"] = searchTerm;
        ViewData["SelectedStatus"] = status;
        ViewData["SelectedSupplier"] = supplierId;
        ViewData["WarehouseCode"] = warehouseCode;
        ViewData["ReqWarehouse"] = reqWarehouse;
        ViewData["ActiveTab"] = tab;

        var ordersTask = _purchaseOrderService.GetAllAsync(searchTerm, status, supplierId, warehouseCode);
        var replenishmentTask = _purchaseOrderService.GetReplenishmentSuggestionsAsync(reqWarehouse, supplierId);
        var suppliersTask = _supplierService.GetLookupAsync(cancellationToken);

        await Task.WhenAll(ordersTask, replenishmentTask, suppliersTask);

        ViewBag.Replenishment = replenishmentTask.Result;
        ViewBag.Suppliers = suppliersTask.Result;

        if (string.Equals(tab, "requisitions", StringComparison.OrdinalIgnoreCase))
        {
            var reqResult = await _purchaseOrderService.GetRecentRequisitionsFromErpAsync(18022650, 20, cancellationToken);
            if (reqResult.IsSuccess)
            {
                ViewBag.Requisitions = reqResult.Value;
            }
            else
            {
                ViewBag.RequisitionsError = reqResult.ErrorMessage;
                ViewBag.Requisitions = Array.Empty<RequisitionSummaryDto>();
            }
        }
        else
        {
            ViewBag.Requisitions = Array.Empty<RequisitionSummaryDto>();
        }

        return View(ordersTask.Result);
    }

    public async Task<IActionResult> Details(long id)
    {
        var order = await _purchaseOrderService.GetByOrderNumberAsync(id);
        if (order == null)
        {
            TempData["Error"] = $"Purchase Order #{id} was not found.";
            return RedirectToAction(nameof(Index));
        }

        return View(order);
    }

    [HttpGet]
    public async Task<IActionResult> Create(string? supplierId = null, string? productIds = null)
    {
        var parsedIds = string.IsNullOrWhiteSpace(productIds)
            ? Array.Empty<string>()
            : productIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var model = await _purchaseOrderService.GetCreateFormContextAsync(supplierId, parsedIds);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PurchaseOrderCreateDto model, CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
        {
            var context = await _purchaseOrderService.GetCreateFormContextAsync(model.SupplierId);
            model.AvailableSuppliers = context.AvailableSuppliers;
            model.AvailableProducts = context.AvailableProducts;
            return View(model);
        }

        var result = await _purchaseOrderService.CreateAsync(model, cancellationToken);
        if (result.IsFailure)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            var context = await _purchaseOrderService.GetCreateFormContextAsync(model.SupplierId);
            model.AvailableSuppliers = context.AvailableSuppliers;
            model.AvailableProducts = context.AvailableProducts;
            return View(model);
        }

        var created = await _purchaseOrderService.GetByOrderNumberAsync(result.Value);
        TempData["Success"] = created?.IsSyncedToErp == true
            ? $"Purchase Order #{result.Value} created and submitted to Unit4 ERP!"
            : $"Purchase Order #{result.Value} created successfully! {created?.ErpSyncMessage}";

        return RedirectToAction(nameof(Details), new { id = result.Value });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SyncFromErp(
        string? warehouseCode = "STORE1",
        int limit = 15,
        CancellationToken cancellationToken = default)
    {
        var result = await _purchaseOrderService.SyncPurchaseOrdersFromErpAsync(warehouseCode, limit, cancellationToken);
        if (result.IsFailure)
        {
            TempData["Error"] = $"Unit4 Purchase Order sync failed: {result.ErrorMessage}";
        }
        else
        {
            TempData["Success"] = result.Value!.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SyncOrder(long id, CancellationToken cancellationToken = default)
    {
        var result = await _purchaseOrderService.SyncSinglePurchaseOrderFromErpAsync(id, cancellationToken);
        if (result.IsFailure)
        {
            TempData["Error"] = $"Failed to refresh PO #{id} from Unit4 ERP: {result.ErrorMessage}";
            return RedirectToAction(nameof(Index));
        }

        TempData["Success"] = $"Purchase Order #{id} synchronized from Unit4 ERP.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(long id, bool syncToErp = true, CancellationToken cancellationToken = default)
    {
        var result = await _purchaseOrderService.CancelOrderAsync(id, syncToErp, cancellationToken);
        if (result.IsFailure)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = $"Purchase Order #{id} has been cancelled.";
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> LiveRequisitions(
        long minOrderNumber = 18022650,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _purchaseOrderService.GetRecentRequisitionsFromErpAsync(minOrderNumber, limit, cancellationToken);
        if (result.IsFailure)
        {
            return StatusCode(502, new { message = result.ErrorMessage });
        }

        return Json(result.Value);
    }
}
