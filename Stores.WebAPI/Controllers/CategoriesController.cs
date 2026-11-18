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
public sealed class CategoriesController(ICategoryService categoryService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<CategoryListDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CategoryListDto>>> GetAll(
        [FromQuery] string? searchTerm,
        [FromQuery] bool includeInactive = true)
    {
        var categories = string.IsNullOrWhiteSpace(searchTerm)
            ? await categoryService.GetAllAsync(includeInactive)
            : await categoryService.SearchAsync(searchTerm, includeInactive);
        return Ok(categories);
    }

    [HttpGet("lookup")]
    [ProducesResponseType(typeof(IReadOnlyList<CategoryLookupDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CategoryLookupDto>>> GetLookup()
    {
        var lookup = await categoryService.GetActiveLookupAsync();
        return Ok(lookup);
    }

    [HttpGet("{id}")]
    [ProducesResponseType(typeof(CategoryEditDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CategoryEditDto>> GetById(string id)
    {
        var category = await categoryService.GetForEditAsync(id);
        return category is null ? NotFound(new { message = $"Category '{id}' was not found." }) : Ok(category);
    }

    [HttpPost]
    [ProducesResponseType(typeof(CategoryListDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CategoryCreateDto model)
    {
        var result = await categoryService.CreateAsync(model);
        if (result.IsFailure)
            return BadRequest(new { message = result.ErrorMessage });

        return CreatedAtAction(nameof(GetById), new { id = result.Value }, new { categoryId = result.Value });
    }

    [HttpPut("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(string id, [FromBody] CategoryEditDto model)
    {
        if (!string.Equals(id, model.CategoryId, StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "Route id does not match model CategoryId." });

        var existing = await categoryService.GetForEditAsync(id);
        if (existing is null)
            return NotFound(new { message = $"Category '{id}' was not found." });

        var result = await categoryService.UpdateAsync(model);
        if (result.IsFailure && result.ErrorMessage == "Category not found.")
            return NotFound(new { message = result.ErrorMessage });

        return result.IsFailure ? BadRequest(new { message = result.ErrorMessage }) : NoContent();
    }

    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(string id)
    {
        if (await categoryService.GetForEditAsync(id) is null)
            return NotFound(new { message = "Category not found." });

        var result = await categoryService.SoftDeleteAsync(id);
        if (result.IsFailure && result.ErrorMessage == "Category not found.")
            return NotFound(new { message = result.ErrorMessage });

        return result.IsFailure ? BadRequest(new { message = result.ErrorMessage }) : NoContent();
    }

    [HttpPost("{id}/reactivate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Reactivate(string id)
    {
        if (await categoryService.GetForEditAsync(id) is null)
            return NotFound(new { message = "Category not found." });

        var result = await categoryService.ReactivateAsync(id);
        if (result.IsFailure && result.ErrorMessage == "Category not found.")
            return NotFound(new { message = result.ErrorMessage });

        return result.IsFailure ? BadRequest(new { message = result.ErrorMessage }) : NoContent();
    }

    [HttpPost("sync")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> SyncFromErp(CancellationToken cancellationToken = default)
    {
        var result = await categoryService.SyncCategoriesFromErpAsync(cancellationToken);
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

        return Ok(new { syncedCount = result.Value, message = $"Synchronized {result.Value} product groups from Unit4 ERP." });
    }
}
