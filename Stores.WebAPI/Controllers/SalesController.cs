using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Application.Interfaces;

namespace Stores.WebAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SalesController : ControllerBase
{
    private readonly ISaleService _saleService;

    public SalesController(ISaleService saleService)
    {
        _saleService = saleService ?? throw new ArgumentNullException(nameof(saleService));
    }

    /// <summary>
    /// Gets all sales transactions.
    /// </summary>
    /// <returns>A list of sales transactions.</returns>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<SaleListDto>>> GetSales()
    {
        var sales = await _saleService.GetAllAsync();
        return Ok(sales);
    }

    /// <summary>
    /// Gets the details of a specific sale transaction by ID.
    /// </summary>
    /// <param name="id">The ID of the sale transaction.</param>
    /// <returns>The sale transaction details.</returns>
    [HttpGet("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SaleDetailsDto>> GetById(int id)
    {
        var model = await _saleService.GetDetailsAsync(id);
        if (model == null)
        {
            return NotFound(new {message = $"Sale transaction with ID #{id} was not found."});
        }

        return Ok(model);
    }

    /// <summary>
    /// Gets lookup datasets (available customers and products) required to construct a new sale order.
    /// </summary>
    /// <returns>A SaleCreateDto containing available customers and products.</returns>
    [HttpGet("lookup-options")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<SaleCreateDto>> GetCreateLookupOptions()
    {
        var model = await _saleService.PrepareCreateViewModelAsync();
        return Ok(model);
    }

    /// <summary>
    /// Creates a new sales transaction.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] SaleCreateDto model)
    {
        if (model.Items == null || !model.Items.Any(i => !string.IsNullOrWhiteSpace(i.ProductId) && i.Quantity > 0))
        {
            ModelState.AddModelError(nameof(model.Items), "At least one product item with valid quantity is required.");
            return BadRequest(ModelState);
        }

        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var result = await _saleService.CreateSaleAsync(model);
        if (result.IsFailure)
        {
            return BadRequest(new { message = result.ErrorMessage });
        }

        return CreatedAtAction(
            nameof(GetById), 
            new { id = result.Value }, 
            new { id = result.Value, message = $"Sale #{result.Value} created successfully!" }
        );
    }

    /// <summary>
    /// Deletes a sales transaction and restores product inventory.
    /// </summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        var existingSale = await _saleService.GetDetailsAsync(id);
        if (existingSale == null)
        {
            return NotFound(new { message = $"Sale #{id} was not found." });
        }

        var result = await _saleService.DeleteSaleAsync(id);
        if (result.IsFailure)
        {
            return BadRequest(new { message = result.ErrorMessage });
        }

        return Ok(new { message = "Sale record deleted and product inventory restored successfully." });
    }
}