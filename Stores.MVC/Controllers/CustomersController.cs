using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using InventoryManagementSystem.Application.Interfaces;
using InventoryManagementSystem.Application.DTOs;

namespace Stores.MVC.Controllers;

public class CustomersController : Controller
{
    private readonly ICustomerService _customerService;

    public CustomersController(ICustomerService customerService)
    {
        _customerService = customerService ?? throw new ArgumentNullException(nameof(customerService));
    }

    public async Task<IActionResult> Index(string? searchTerm)
    {
        ViewData["CurrentSearch"] = searchTerm;
        var customers = string.IsNullOrWhiteSpace(searchTerm)
            ? await _customerService.GetAllAsync()
            : await _customerService.SearchAsync(searchTerm);

        return View(customers);
    }

    public async Task<IActionResult> Details(int id)
    {
        var model = await _customerService.GetDetailsAsync(id);
        if (model == null)
        {
            TempData["Error"] = "Customer not found.";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    public IActionResult Create()
    {
        return View(new CustomerCreateDto());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CustomerCreateDto model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await _customerService.CreateAsync(model);
        if (result.IsFailure)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            return View(model);
        }

        TempData["Success"] = $"Customer '{model.FirstName} {model.LastName}' registered successfully!";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var model = await _customerService.GetForEditAsync(id);
        if (model == null)
        {
            TempData["Error"] = "Customer not found.";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(CustomerEditDto model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await _customerService.UpdateAsync(model);
        if (result.IsFailure)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            return View(model);
        }

        TempData["Success"] = $"Customer '{model.FirstName} {model.LastName}' updated successfully!";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(int id)
    {
        var model = await _customerService.GetDetailsAsync(id);
        if (model == null)
        {
            TempData["Error"] = "Customer not found.";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var result = await _customerService.DeleteAsync(id);
        if (result.IsFailure)
        {
            TempData["Error"] = result.ErrorMessage;
            return RedirectToAction(nameof(Delete), new { id });
        }

        TempData["Success"] = "Customer deleted successfully.";
        return RedirectToAction(nameof(Index));
    }
}
