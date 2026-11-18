using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Application.Interfaces;

namespace Stores.WebAPI.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class PurchaseOrdersController : ControllerBase
{
    private readonly IPurchaseOrderService _purchaseOrderService;

    public PurchaseOrdersController(IPurchaseOrderService purchaseOrderService)
    {
        _purchaseOrderService = purchaseOrderService ?? throw new ArgumentNullException(nameof(purchaseOrderService));
    }

    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<PurchaseOrderListDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<PurchaseOrderListDto>>> GetAll(
        [FromQuery] string? searchTerm = null,
        [FromQuery] string? status = null,
        [FromQuery] string? supplierId = null,
        [FromQuery] string? warehouseCode = null)
    {
        var orders = await _purchaseOrderService.GetAllAsync(searchTerm, status, supplierId, warehouseCode);
        return Ok(orders);
    }

    [HttpGet("{orderNumber:long}")]
    [ProducesResponseType(typeof(PurchaseOrderDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PurchaseOrderDetailsDto>> GetByOrderNumber(long orderNumber)
    {
        var order = await _purchaseOrderService.GetByOrderNumberAsync(orderNumber);
        if (order == null)
            return NotFound(new { message = $"Purchase Order #{orderNumber} was not found." });

        return Ok(order);
    }

    [HttpGet("create-context")]
    [ProducesResponseType(typeof(PurchaseOrderCreateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PurchaseOrderCreateDto>> GetCreateContext(
        [FromQuery] string? supplierId = null,
        [FromQuery] string? productIds = null)
    {
        var parsedIds = string.IsNullOrWhiteSpace(productIds)
            ? Array.Empty<string>()
            : productIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var context = await _purchaseOrderService.GetCreateFormContextAsync(supplierId, parsedIds);
        return Ok(context);
    }

    [HttpGet("replenishment-suggestions")]
    [ProducesResponseType(typeof(IEnumerable<ReplenishmentSuggestionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<ReplenishmentSuggestionDto>>> GetReplenishmentSuggestions(
        [FromQuery] string? warehouseCode = "STORE1",
        [FromQuery] string? supplierId = null)
    {
        var suggestions = await _purchaseOrderService.GetReplenishmentSuggestionsAsync(warehouseCode, supplierId);
        return Ok(suggestions);
    }

    [HttpGet("requisitions/live")]
    [ProducesResponseType(typeof(IEnumerable<RequisitionSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetLiveRequisitions(
        [FromQuery] long minOrderNumber = 18022650,
        [FromQuery] int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _purchaseOrderService.GetRecentRequisitionsFromErpAsync(minOrderNumber, limit, cancellationToken);
        if (result.IsFailure)
        {
            return StatusCode(MapErrorStatus(result.ErrorCode), new { message = result.ErrorMessage });
        }

        return Ok(result.Value);
    }

    [HttpPost]
    [ProducesResponseType(typeof(PurchaseOrderDetailsDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(
        [FromBody] PurchaseOrderCreateDto model,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var result = await _purchaseOrderService.CreateAsync(model, cancellationToken);
        if (result.IsFailure)
            return BadRequest(new { message = result.ErrorMessage });

        var created = await _purchaseOrderService.GetByOrderNumberAsync(result.Value);
        return CreatedAtAction(
            nameof(GetByOrderNumber),
            new { orderNumber = result.Value },
            created ?? (object)new { orderNumber = result.Value });
    }

    [HttpPost("sync")]
    [ProducesResponseType(typeof(PurchaseOrderSyncSummaryDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SyncFromErp(
        [FromQuery] string? warehouseCode = "STORE1",
        [FromQuery] int limit = 15,
        CancellationToken cancellationToken = default)
    {
        var result = await _purchaseOrderService.SyncPurchaseOrdersFromErpAsync(warehouseCode, limit, cancellationToken);
        if (result.IsFailure)
        {
            return StatusCode(MapErrorStatus(result.ErrorCode), new { message = result.ErrorMessage });
        }

        return Ok(result.Value);
    }

    [HttpPost("{orderNumber:long}/sync")]
    [ProducesResponseType(typeof(PurchaseOrderDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SyncSingleOrder(long orderNumber, CancellationToken cancellationToken = default)
    {
        var result = await _purchaseOrderService.SyncSinglePurchaseOrderFromErpAsync(orderNumber, cancellationToken);
        if (result.IsFailure)
        {
            if (result.ErrorCode == "not_found")
                return NotFound(new { message = result.ErrorMessage });

            return StatusCode(MapErrorStatus(result.ErrorCode), new { message = result.ErrorMessage });
        }

        return Ok(result.Value);
    }

    [HttpPost("{orderNumber:long}/cancel")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Cancel(
        long orderNumber,
        [FromQuery] bool syncToErp = true,
        CancellationToken cancellationToken = default)
    {
        var result = await _purchaseOrderService.CancelOrderAsync(orderNumber, syncToErp, cancellationToken);
        if (result.IsFailure)
            return BadRequest(new { message = result.ErrorMessage });

        return Ok(new { message = $"Purchase Order #{orderNumber} cancelled successfully." });
    }

    private static int MapErrorStatus(string? errorCode) => errorCode switch
    {
        "timeout" => StatusCodes.Status504GatewayTimeout,
        "401" or "403" => StatusCodes.Status401Unauthorized,
        _ => StatusCodes.Status502BadGateway
    };
}
