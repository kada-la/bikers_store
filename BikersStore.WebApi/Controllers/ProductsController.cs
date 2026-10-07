// using System;
// using System.Collections.Generic;
// using System.Threading.Tasks;
// using Microsoft.AspNetCore.Http;
// using Microsoft.AspNetCore.Mvc;
// using SalesManagementSystem.Application.DTOs;
// using SalesManagementSystem.Application.Interfaces;

// namespace BikersStore.WebApi.Controllers;

// [ApiController]
// [Route("api/[controller]")]
// public class ProductsController : ControllerBase
// {
//     private readonly IProductService _productService;

//     public ProductsController(IProductService productService)
//     {
//         _productService = productService ?? throw new ArgumentNullException(nameof(productService));
//     }

//     /// <summary>
//     /// Retrieves all products with their category and supplier information.
//     /// </summary>
//     [HttpGet]
//     [ProducesResponseType(typeof(IReadOnlyList<ProductListDto>), StatusCodes.Status200OK)]
//     public async Task<IActionResult> GetAll([FromQuery] string? search = null, [FromQuery] int? categoryId = null, [FromQuery] bool includeInactive = false)
//     {
//         if (!string.IsNullOrWhiteSpace(search) || categoryId.HasValue)
//         {
//             var filtered = await _productService.SearchAndFilterAsync(search, categoryId, includeInactive);
//             return Ok(filtered);
//         }

//         var products = await _productService.GetAllAsync(includeInactive);
//         return Ok(products);
//     }

//     /// <summary>
//     /// Gets active products available for sale with pricing, stock, and supplier info.
//     /// </summary>
//     [HttpGet("lookup")]
//     [ProducesResponseType(typeof(IReadOnlyList<ProductLookupDto>), StatusCodes.Status200OK)]
//     public async Task<IActionResult> GetLookup()
//     {
//         var lookup = await _productService.GetAvailableForSaleLookupAsync();
//         return Ok(lookup);
//     }

//     /// <summary>
//     /// Retrieves detailed product information including sales summary and supplier details.
//     /// </summary>
//     [HttpGet("{id:int}")]
//     [ProducesResponseType(typeof(ProductDetailsDto), StatusCodes.Status200OK)]
//     [ProducesResponseType(StatusCodes.Status404NotFound)]
//     public async Task<IActionResult> GetById(int id)
//     {
//         var product = await _productService.GetDetailsAsync(id);
//         if (product == null)
//             return NotFound(new { message = $"Product with ID {id} was not found." });

//         return Ok(product);
//     }

//     /// <summary>
//     /// Creates a new product with category and optional supplier association.
//     /// </summary>
//     [HttpPost]
//     [ProducesResponseType(StatusCodes.Status201Created)]
//     [ProducesResponseType(StatusCodes.Status400BadRequest)]
//     public async Task<IActionResult> Create([FromBody] ProductCreateDto dto)
//     {
//         if (!ModelState.IsValid)
//             return BadRequest(ModelState);

//         var result = await _productService.CreateAsync(dto);
//         if (result.IsFailure)
//             return BadRequest(new { message = result.ErrorMessage });

//         return CreatedAtAction(nameof(GetById), new { id = result.Value }, new { productId = result.Value });
//     }

//     /// <summary>
//     /// Updates an existing product.
//     /// </summary>
//     [HttpPut("{id:int}")]
//     [ProducesResponseType(StatusCodes.Status204NoContent)]
//     [ProducesResponseType(StatusCodes.Status400BadRequest)]
//     public async Task<IActionResult> Update(int id, [FromBody] ProductEditDto dto)
//     {
//         if (id != dto.ProductId)
//             return BadRequest(new { message = "Product ID mismatch." });

//         if (!ModelState.IsValid)
//             return BadRequest(ModelState);

//         var result = await _productService.UpdateAsync(dto);
//         if (result.IsFailure)
//             return BadRequest(new { message = result.ErrorMessage });

//         return NoContent();
//     }

//     /// <summary>
//     /// Soft deletes a product (sets IsActive = false).
//     /// </summary>
//     [HttpDelete("{id:int}")]
//     [ProducesResponseType(StatusCodes.Status204NoContent)]
//     [ProducesResponseType(StatusCodes.Status400BadRequest)]
//     public async Task<IActionResult> Delete(int id)
//     {
//         var result = await _productService.SoftDeleteAsync(id);
//         if (result.IsFailure)
//             return BadRequest(new { message = result.ErrorMessage });

//         return NoContent();
//     }

//     /// <summary>
//     /// Reactivates an inactive product.
//     /// </summary>
//     [HttpPost("{id:int}/reactivate")]
//     [ProducesResponseType(StatusCodes.Status204NoContent)]
//     [ProducesResponseType(StatusCodes.Status400BadRequest)]
//     public async Task<IActionResult> Reactivate(int id)
//     {
//         var result = await _productService.ReactivateAsync(id);
//         if (result.IsFailure)
//             return BadRequest(new { message = result.ErrorMessage });

//         return NoContent();
//     }
// }
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SalesManagementSystem.Application.DTOs;
using SalesManagementSystem.Application.Interfaces;

namespace BikersStore.WebApi.Controllers;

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
        _productService  = productService  ?? throw new ArgumentNullException(nameof(productService));
        _categoryService = categoryService ?? throw new ArgumentNullException(nameof(categoryService));
        _supplierService = supplierService ?? throw new ArgumentNullException(nameof(supplierService));
    }

    // ------------------------------------------------------------------
    //  List & Details
    // ------------------------------------------------------------------

    /// <summary>
    /// Gets all products with optional search, category filter, and inactive inclusion.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<ProductListDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<ProductListDto>>> GetAll(
        [FromQuery] string? searchTerm,
        [FromQuery] int? categoryId,
        [FromQuery] bool includeInactive = true)
    {
        var products = await _productService.SearchAndFilterAsync(searchTerm, categoryId, includeInactive);
        return Ok(products);
    }

    /// <summary>
    /// Gets a single product's full details.
    /// </summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ProductDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDetailsDto>> GetById(int id)
    {
        var product = await _productService.GetDetailsAsync(id);
        if (product == null)
            return NotFound(new { message = $"Product #{id} was not found." });

        return Ok(product);
    }

    // ------------------------------------------------------------------
    //  Create
    // ------------------------------------------------------------------

    /// <summary>
    /// Gets lookup datasets (categories + suppliers) required to build a new product form.
    /// </summary>
    [HttpGet("lookup-options")]
    [ProducesResponseType(typeof(ProductCreateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ProductCreateDto>> GetCreateLookupOptions()
    {
        var model = new ProductCreateDto();
        await PopulateLookupsAsync(model);
        return Ok(model);
    }

    /// <summary>
    /// Creates a new product.
    /// </summary>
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

    /// <summary>
    /// Gets a product for editing, with categories and suppliers populated.
    /// </summary>
    [HttpGet("{id:int}/edit")]
    [ProducesResponseType(typeof(ProductEditDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductEditDto>> GetForEdit(int id)
    {
        var model = await _productService.GetForEditAsync(id);
        if (model == null)
            return NotFound(new { message = $"Product #{id} was not found." });

        await PopulateLookupsAsync(model);
        return Ok(model);
    }

    /// <summary>
    /// Updates an existing product.
    /// </summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, [FromBody] ProductEditDto model)
    {
        if (id != model.ProductId)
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

    /// <summary>
    /// Soft-deletes (deactivates) a product.
    /// </summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        var existing = await _productService.GetDetailsAsync(id);
        if (existing == null)
            return NotFound(new { message = $"Product #{id} was not found." });

        var result = await _productService.SoftDeleteAsync(id);
        if (result.IsFailure)
            return BadRequest(new { message = result.ErrorMessage });

        return Ok(new { message = "Product deactivated successfully (Soft Deleted)." });
    }

    /// <summary>
    /// Reactivates a soft-deleted product.
    /// </summary>
    [HttpPost("{id:int}/reactivate")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Reactivate(int id)
    {
        var result = await _productService.ReactivateAsync(id);
        if (result.IsFailure)
            return BadRequest(new { message = result.ErrorMessage });

        return Ok(new { message = "Product reactivated successfully!" });
    }

    // ------------------------------------------------------------------
    //  Lookup / AJAX
    // ------------------------------------------------------------------

    /// <summary>
    /// Returns all active products available for sale (id, name, price, stock, category, supplier).
    /// Used by the sale-creation page.
    /// </summary>
    [HttpGet("lookup")]
    [ProducesResponseType(typeof(IEnumerable<ProductLookupDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<ProductLookupDto>>> GetLookup()
    {
        var lookup = await _productService.GetAvailableForSaleLookupAsync();
        return Ok(lookup);
    }

    /// <summary>
    /// Lightweight endpoint for live pricing &amp; stock when a product is picked on the sale form.
    /// </summary>
    [HttpGet("{id:int}/details")]
    [ProducesResponseType(typeof(ProductLookupDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductLookupDto>> GetProductDetails(int id)
    {
        var lookup = await _productService.GetProductLookupByIdAsync(id);
        if (lookup == null)
            return NotFound(new { message = $"Product #{id} was not found." });

        return Ok(lookup);
    }

    // ------------------------------------------------------------------
    //  Helpers
    // ------------------------------------------------------------------

    private async Task PopulateLookupsAsync(ProductCreateDto model)
    {
        model.AvailableCategories = await _categoryService.GetActiveLookupAsync();
        model.AvailableSuppliers  = await _supplierService.GetLookupAsync();
    }

    private async Task PopulateLookupsAsync(ProductEditDto model)
    {
        model.AvailableCategories = await _categoryService.GetActiveLookupAsync();
        model.AvailableSuppliers  = await _supplierService.GetLookupAsync();
    }
}