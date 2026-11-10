using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Application.Interfaces;

namespace Stores.WebAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class CustomersController(ICustomerService customerService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<CustomerListDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CustomerListDto>>> GetAll([FromQuery] string? searchTerm)
    {
        var customers = string.IsNullOrWhiteSpace(searchTerm)
            ? await customerService.GetAllAsync()
            : await customerService.SearchAsync(searchTerm);
        return Ok(customers);
    }

    [HttpGet("lookup")]
    [ProducesResponseType(typeof(IReadOnlyList<CustomerLookupDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CustomerLookupDto>>> GetLookup()
    {
        var customers = await customerService.GetLookupAsync();
        return Ok(customers);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(CustomerDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CustomerDetailsDto>> GetById(int id)
    {
        var customer = await customerService.GetDetailsAsync(id);
        return customer is null ? NotFound() : Ok(customer);
    }

    [HttpGet("{id:int}/edit")]
    [ProducesResponseType(typeof(CustomerEditDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CustomerEditDto>> GetForEdit(int id)
    {
        var customer = await customerService.GetForEditAsync(id);
        return customer is null ? NotFound() : Ok(customer);
    }

    [HttpPost]
    [ProducesResponseType(typeof(CustomerDetailsDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CustomerCreateDto model)
    {
        var result = await customerService.CreateAsync(model);
        if (result.IsFailure)
            return BadRequest(new { message = result.ErrorMessage });

        return CreatedAtAction(nameof(GetById), new { id = result.Value }, new { customerId = result.Value });
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, [FromBody] CustomerEditDto model)
    {
        if (id != model.CustomerId)
            return BadRequest(new { message = "Route id does not match model CustomerId." });

        var existing = await customerService.GetForEditAsync(id);
        if (existing is null)
            return NotFound();

        var result = await customerService.UpdateAsync(model);
        if (result.IsFailure && result.ErrorMessage == "Customer not found.")
            return NotFound(new { message = result.ErrorMessage });

        return result.IsFailure ? BadRequest(new { message = result.ErrorMessage }) : NoContent();
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        var existing = await customerService.GetDetailsAsync(id);
        if (existing is null)
            return NotFound();

        var result = await customerService.DeleteAsync(id);
        if (result.IsFailure && result.ErrorMessage == "Customer not found.")
            return NotFound(new { message = result.ErrorMessage });

        return result.IsFailure
            ? Conflict(new { message = result.ErrorMessage })
            : NoContent();
    }
}
