using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using InventoryManagementSystem.Application.Common;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Application.Interfaces;
using InventoryManagementSystem.Domain.Common;

namespace Stores.WebAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SuppliersController : ControllerBase
{
    private readonly ISupplierService _supplierService;

    public SuppliersController(ISupplierService supplierService)
    {
        _supplierService = supplierService ?? throw new ArgumentNullException(nameof(supplierService));
    }

    /// <summary>
    /// Gets all suppliers.
    /// </summary>
    /// <param name="liveErp">If true, queries live supplier objects from Unit4 ERP.</param>
    /// <param name="offset">Live ERP result offset.</param>
    /// <param name="limit">Maximum number of live ERP results (1–100).</param>
    /// <param name="cancellationToken"></param>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<SupplierListDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] bool liveErp = false,
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, 100)] int limit = 50,
        CancellationToken cancellationToken = default)
    {
        var result = await _supplierService.GetAllAsync(liveErp, offset, limit, cancellationToken);
        if (result.IsFailure)
        {
            var statusCode = GetUpstreamFailureStatusCode(result);
            return StatusCode(statusCode, Problem(
                statusCode: statusCode,
                title: "Supplier list request to Unit4 ERP failed.",
                detail: result.ErrorMessage));
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Searches suppliers by name, ID, email, city, or country.
    /// </summary>
    [HttpGet("search")]
    [ProducesResponseType(typeof(IReadOnlyList<SupplierListDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Search([FromQuery] string query, CancellationToken cancellationToken = default)
    {
        var suppliers = await _supplierService.SearchAsync(query, cancellationToken);
        return Ok(suppliers);
    }

    /// <summary>
    /// Gets active suppliers lookup for product forms and dropdowns.
    /// </summary>
    [HttpGet("lookup")]
    [ProducesResponseType(typeof(IReadOnlyList<SupplierLookupDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetLookup(CancellationToken cancellationToken = default)
    {
        var lookup = await _supplierService.GetLookupAsync(cancellationToken);
        return Ok(lookup);
    }

    /// <summary>
    /// Gets live supplier groups from Unit4 ERP for supplier creation dropdowns.
    /// </summary>
    [HttpGet("groups")]
    [ProducesResponseType(typeof(IReadOnlyList<CodeDescriptionOption>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSupplierGroups(CancellationToken cancellationToken = default)
    {
        var result = await _supplierService.GetSupplierGroupsAsync(cancellationToken);
        if (result.IsFailure)
        {
            var statusCode = GetUpstreamFailureStatusCode(result);
            return StatusCode(statusCode, Problem(
                statusCode: statusCode,
                title: "Supplier groups request to Unit4 ERP failed.",
                detail: result.ErrorMessage));
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Gets detailed information for a specific supplier.
    /// </summary>
    /// <param name="id">Supplier ID</param>
    /// <param name="fromErp">If true, refreshes the local supplier from Unit4 ERP even when it is already stored locally.</param>
    /// <param name="cancellationToken"></param>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(SupplierDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(string id, [FromQuery] bool fromErp = false, CancellationToken cancellationToken = default)
    {
        var result = await _supplierService.GetByIdAsync(id, fromErp, cancellationToken);
        if (result.IsFailure)
        {
            if (result.ErrorCode == "not_found")
                return NotFound(new { message = result.ErrorMessage });

            var statusCode = GetUpstreamFailureStatusCode(result);
            return StatusCode(statusCode, Problem(
                statusCode: statusCode,
                title: "Supplier request to Unit4 ERP failed.",
                detail: result.ErrorMessage));
        }

        if (result.Value == null)
            return NotFound(new { message = $"Supplier with ID '{id}' was not found." });

        return Ok(result.Value);
    }

    /// <summary>
    /// Creates a new supplier in Unit4 ERP test environment and records a local shadow reference copy.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(SupplierDetailsDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateSupplierDto dto, CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var result = await _supplierService.CreateAsync(dto, cancellationToken);
        if (result.IsFailure)
        {
            var statusCode = GetUpstreamFailureStatusCode(result);
            return StatusCode(statusCode, Problem(
                statusCode: statusCode,
                title: "Supplier creation in Unit4 ERP failed.",
                detail: result.ErrorMessage));
        }

        return CreatedAtAction(nameof(GetById), new { id = result.Value.SupplierId }, result.Value);
    }

    /// <summary>
    /// Updates local supplier information.
    /// </summary>
    [HttpPut("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(string id, [FromBody] UpdateSupplierDto dto, CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var result = await _supplierService.UpdateAsync(id, dto, cancellationToken);
        if (result.IsFailure)
        {
            return BadRequest(new { message = result.ErrorMessage });
        }

        return NoContent();
    }

    /// <summary>
    /// Closes a supplier in Unit4 ERP (sets status to 'C') and marks local record closed.
    /// </summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Close(string id, CancellationToken cancellationToken = default)
    {
        var result = await _supplierService.CloseAsync(id, cancellationToken);
        if (result.IsFailure)
        {
            return BadRequest(new { message = result.ErrorMessage });
        }

        return NoContent();
    }

    /// <summary>
    /// Assigns a product to this supplier.
    /// </summary>
    [HttpPost("{id}/products/{productId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AssignProduct(string id, string productId, CancellationToken cancellationToken = default)
    {
        var result = await _supplierService.AssignProductAsync(id, productId, cancellationToken);
        if (result.IsFailure)
            return BadRequest(new { message = result.ErrorMessage });

        return NoContent();
    }

    /// <summary>
    /// Unassigns a product from this supplier.
    /// </summary>
    [HttpDelete("{id}/products/{productId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UnassignProduct(string id, string productId, CancellationToken cancellationToken = default)
    {
        var result = await _supplierService.UnassignProductAsync(id, productId, cancellationToken);
        if (result.IsFailure)
            return BadRequest(new { message = result.ErrorMessage });

        return NoContent();
    }

    private static int GetUpstreamFailureStatusCode(Result result) =>
        result.ErrorCode switch
        {
            "timeout" => StatusCodes.Status504GatewayTimeout,
            "422" => StatusCodes.Status422UnprocessableEntity,
            _ => StatusCodes.Status502BadGateway
        };
}
