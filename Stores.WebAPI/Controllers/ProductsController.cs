using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Application.Interfaces;

namespace Stores.WebAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController : ControllerBase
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

    // ------------------------------------------------------------------
    //  List & Details
    // ------------------------------------------------------------------

    /// <summary>
    /// Gets all products with optional search, category, warehouse, stocked, and inactive filters.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<ProductListDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<ProductListDto>>> GetAll(
        [FromQuery] string? searchTerm,
        [FromQuery] string? categoryId,
        [FromQuery] bool includeInactive = true,
        [FromQuery] string? warehouseCode = null,
        [FromQuery] bool? onlyStocked = null)
    {
        var products = await _productService.SearchAndFilterAsync(searchTerm, categoryId, includeInactive, warehouseCode, onlyStocked);
        return Ok(products);
    }

    /// <summary>
    /// Gets a single product's full details.
    /// </summary>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(ProductDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDetailsDto>> GetById(string id)
    {
        var product = await _productService.GetDetailsAsync(id);
        if (product == null)
            return NotFound(new { message = $"Product '{id}' was not found." });

        return Ok(product);
    }

    // ------------------------------------------------------------------
    //  Unit4 ERP Synchronization
    // ------------------------------------------------------------------

    /// <summary>
    /// Synchronizes Unit4 Product Groups, Products, Stock Levels, and Purchase Prices.
    /// </summary>
    [HttpPost("sync")]
    [ProducesResponseType(typeof(CatalogSyncSummaryDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SyncFromErp(
        [FromQuery] string? warehouseCode = null,
        [FromQuery] bool onlyStocked = false,
        CancellationToken cancellationToken = default)
    {
        var result = await _productService.SyncCatalogFromErpAsync(warehouseCode, onlyStocked, cancellationToken);
        if (result.IsFailure)
        {
            var statusCode = result.ErrorCode switch
            {
                "timeout" => StatusCodes.Status504GatewayTimeout,
                "401" or "403" => StatusCodes.Status401Unauthorized,
                _ => StatusCodes.Status502BadGateway
            };
            return StatusCode(statusCode, new { message = result.ErrorMessage });
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Synchronizes or imports a single product by Unit4 ProductId.
    /// </summary>
    [HttpPost("{id}/sync")]
    [ProducesResponseType(typeof(ProductDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SyncProductById(string id, CancellationToken cancellationToken = default)
    {
        var result = await _productService.SyncProductByIdFromErpAsync(id, cancellationToken);
        if (result.IsFailure)
        {
            if (result.ErrorCode == "not_found")
                return NotFound(new { message = result.ErrorMessage });

            var statusCode = result.ErrorCode switch
            {
                "timeout" => StatusCodes.Status504GatewayTimeout,
                "401" or "403" => StatusCodes.Status401Unauthorized,
                _ => StatusCodes.Status502BadGateway
            };
            return StatusCode(statusCode, new { message = result.ErrorMessage });
        }

        return Ok(result.Value);
    }

    // ------------------------------------------------------------------
    //  Create
    // ------------------------------------------------------------------

    [HttpGet("lookup-options")]
    [ProducesResponseType(typeof(ProductCreateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ProductCreateDto>> GetCreateLookupOptions()
    {
        var model = new ProductCreateDto();
        await PopulateLookupsAsync(model);
        return Ok(model);
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] ProductCreateDto model)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var result = await _productService.CreateAsync(model);
        if (result.IsFailure)
            return BadRequest(new { message = result.ErrorMessage });

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value },
            new { id = result.Value, message = $"Product '{model.ProductName}' created successfully!" }
        );
    }

    // ------------------------------------------------------------------
    //  Edit
    // ------------------------------------------------------------------

    [HttpGet("{id}/edit")]
    [ProducesResponseType(typeof(ProductEditDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductEditDto>> GetForEdit(string id)
    {
        var model = await _productService.GetForEditAsync(id);
        if (model == null)
            return NotFound(new { message = $"Product '{id}' was not found." });

        await PopulateLookupsAsync(model);
        return Ok(model);
    }

    [HttpPut("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(string id, [FromBody] ProductEditDto model)
    {
        if (!string.Equals(id, model.ProductId, StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "Route id does not match model ProductId." });

        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var result = await _productService.UpdateAsync(model);
        if (result.IsFailure)
            return BadRequest(new { message = result.ErrorMessage });

        return Ok(new { id, message = $"Product '{model.ProductName}' updated successfully!" });
    }

    // ------------------------------------------------------------------
    //  Delete / Reactivate
    // ------------------------------------------------------------------

    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id)
    {
        var existing = await _productService.GetDetailsAsync(id);
        if (existing == null)
            return NotFound(new { message = $"Product '{id}' was not found." });

        var result = await _productService.SoftDeleteAsync(id);
        if (result.IsFailure)
            return BadRequest(new { message = result.ErrorMessage });

        return Ok(new { message = "Product deactivated successfully (Soft Deleted)." });
    }

    [HttpPost("{id}/reactivate")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Reactivate(string id)
    {
        var result = await _productService.ReactivateAsync(id);
        if (result.IsFailure)
            return BadRequest(new { message = result.ErrorMessage });

        return Ok(new { message = "Product reactivated successfully!" });
    }

    // ------------------------------------------------------------------
    //  Lookup / AJAX
    // ------------------------------------------------------------------

    [HttpGet("lookup")]
    [ProducesResponseType(typeof(IEnumerable<ProductLookupDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<ProductLookupDto>>> GetLookup()
    {
        var lookup = await _productService.GetAvailableForSaleLookupAsync();
        return Ok(lookup);
    }

    [HttpGet("{id}/details")]
    [ProducesResponseType(typeof(ProductLookupDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductLookupDto>> GetProductDetails(string id)
    {
        var lookup = await _productService.GetProductLookupByIdAsync(id);
        if (lookup == null)
            return NotFound(new { message = $"Product '{id}' was not found." });

        return Ok(lookup);
    }

    private async Task PopulateLookupsAsync(ProductCreateDto model)
    {
        model.AvailableCategories = await _categoryService.GetActiveLookupAsync();
        model.AvailableSuppliers = await _supplierService.GetLookupAsync();
    }

    private async Task PopulateLookupsAsync(ProductEditDto model)
    {
        model.AvailableCategories = await _categoryService.GetActiveLookupAsync();
        model.AvailableSuppliers = await _supplierService.GetLookupAsync();
    }
}
