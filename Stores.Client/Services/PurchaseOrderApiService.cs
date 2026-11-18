using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using InventoryManagementSystem.Application.DTOs;
using Stores.Client.Models;

namespace Stores.Client.Services;

public sealed class PurchaseOrderApiService
{
    private readonly HttpClient _http;

    public PurchaseOrderApiService(HttpClient http)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
    }

    public async Task<(List<PurchaseOrderListDto> Orders, string? Error)> GetOrdersAsync(PurchaseOrderFilterModel filter)
    {
        try
        {
            var query = new List<string>();
            if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
                query.Add($"searchTerm={Uri.EscapeDataString(filter.SearchTerm)}");
            if (!string.IsNullOrWhiteSpace(filter.Status))
                query.Add($"status={Uri.EscapeDataString(filter.Status)}");
            if (!string.IsNullOrWhiteSpace(filter.SupplierId))
                query.Add($"supplierId={Uri.EscapeDataString(filter.SupplierId)}");
            if (!string.IsNullOrWhiteSpace(filter.WarehouseCode))
                query.Add($"warehouseCode={Uri.EscapeDataString(filter.WarehouseCode)}");

            var url = query.Count > 0 ? $"api/purchaseorders?{string.Join("&", query)}" : "api/purchaseorders";
            using var response = await _http.GetAsync(url);
            if (!response.IsSuccessStatusCode)
            {
                return ([], await ApiErrorMessage.ReadAsync(response));
            }

            var orders = await response.Content.ReadFromJsonAsync<List<PurchaseOrderListDto>>() ?? [];
            return (orders, null);
        }
        catch (Exception ex)
        {
            return ([], $"Could not load purchase orders: {ex.Message}");
        }
    }

    public async Task<(PurchaseOrderDetailsDto? Order, string? Error)> GetOrderDetailsAsync(long orderNumber)
    {
        try
        {
            using var response = await _http.GetAsync($"api/purchaseorders/{orderNumber}");
            if (!response.IsSuccessStatusCode)
            {
                return (null, await ApiErrorMessage.ReadAsync(response));
            }

            var order = await response.Content.ReadFromJsonAsync<PurchaseOrderDetailsDto>();
            return (order, null);
        }
        catch (Exception ex)
        {
            return (null, $"Could not load purchase order #{orderNumber}: {ex.Message}");
        }
    }

    public async Task<(PurchaseOrderCreateDto? Context, string? Error)> GetCreateContextAsync(string? supplierId = null, string? productIds = null)
    {
        try
        {
            var query = new List<string>();
            if (!string.IsNullOrWhiteSpace(supplierId))
                query.Add($"supplierId={Uri.EscapeDataString(supplierId)}");
            if (!string.IsNullOrWhiteSpace(productIds))
                query.Add($"productIds={Uri.EscapeDataString(productIds)}");

            var url = query.Count > 0
                ? $"api/purchaseorders/create-context?{string.Join("&", query)}"
                : "api/purchaseorders/create-context";

            using var response = await _http.GetAsync(url);
            if (!response.IsSuccessStatusCode)
            {
                return (null, await ApiErrorMessage.ReadAsync(response));
            }

            var context = await response.Content.ReadFromJsonAsync<PurchaseOrderCreateDto>();
            return (context, null);
        }
        catch (Exception ex)
        {
            return (null, $"Could not initialize purchase order form: {ex.Message}");
        }
    }

    public async Task<(List<ReplenishmentSuggestionDto> Suggestions, string? Error)> GetReplenishmentSuggestionsAsync(string? warehouseCode = "STORE1")
    {
        try
        {
            var url = string.IsNullOrWhiteSpace(warehouseCode)
                ? "api/purchaseorders/replenishment-suggestions?warehouseCode="
                : $"api/purchaseorders/replenishment-suggestions?warehouseCode={Uri.EscapeDataString(warehouseCode)}";

            using var response = await _http.GetAsync(url);
            if (!response.IsSuccessStatusCode)
            {
                return ([], await ApiErrorMessage.ReadAsync(response));
            }

            var list = await response.Content.ReadFromJsonAsync<List<ReplenishmentSuggestionDto>>() ?? [];
            return (list, null);
        }
        catch (Exception ex)
        {
            return ([], $"Could not load replenishment suggestions: {ex.Message}");
        }
    }

    public async Task<(List<RequisitionSummaryDto> Requisitions, string? Error)> GetLiveRequisitionsAsync(long minOrderNumber = 18022650, int limit = 20)
    {
        try
        {
            using var response = await _http.GetAsync($"api/purchaseorders/requisitions/live?minOrderNumber={minOrderNumber}&limit={limit}");
            if (!response.IsSuccessStatusCode)
            {
                return ([], await ApiErrorMessage.ReadAsync(response));
            }

            var list = await response.Content.ReadFromJsonAsync<List<RequisitionSummaryDto>>() ?? [];
            return (list, null);
        }
        catch (Exception ex)
        {
            return ([], $"Could not load live Unit4 requisitions: {ex.Message}");
        }
    }

    public async Task<(PurchaseOrderDetailsDto? Created, string? Error)> CreateAsync(PurchaseOrderCreateDto model)
    {
        try
        {
            using var response = await _http.PostAsJsonAsync("api/purchaseorders", model);
            if (!response.IsSuccessStatusCode)
            {
                return (null, await ApiErrorMessage.ReadAsync(response));
            }

            var created = await response.Content.ReadFromJsonAsync<PurchaseOrderDetailsDto>();
            return (created, null);
        }
        catch (Exception ex)
        {
            return (null, $"Failed to create purchase order: {ex.Message}");
        }
    }

    public async Task<(PurchaseOrderSyncSummaryDto? Summary, string? Error)> SyncFromErpAsync(string? warehouseCode = "STORE1", int limit = 15)
    {
        try
        {
            var url = string.IsNullOrWhiteSpace(warehouseCode)
                ? $"api/purchaseorders/sync?warehouseCode=&limit={limit}"
                : $"api/purchaseorders/sync?warehouseCode={Uri.EscapeDataString(warehouseCode)}&limit={limit}";

            using var response = await _http.PostAsync(url, null);
            if (!response.IsSuccessStatusCode)
            {
                return (null, await ApiErrorMessage.ReadAsync(response));
            }

            var summary = await response.Content.ReadFromJsonAsync<PurchaseOrderSyncSummaryDto>();
            return (summary, null);
        }
        catch (Exception ex)
        {
            return (null, $"ERP Purchase Order sync failed: {ex.Message}");
        }
    }

    public async Task<(PurchaseOrderDetailsDto? Order, string? Error)> SyncSingleOrderAsync(long orderNumber)
    {
        try
        {
            using var response = await _http.PostAsync($"api/purchaseorders/{orderNumber}/sync", null);
            if (!response.IsSuccessStatusCode)
            {
                return (null, await ApiErrorMessage.ReadAsync(response));
            }

            var order = await response.Content.ReadFromJsonAsync<PurchaseOrderDetailsDto>();
            return (order, null);
        }
        catch (Exception ex)
        {
            return (null, $"Failed to pull PO #{orderNumber}: {ex.Message}");
        }
    }

    public async Task<(bool Success, string? Error)> CancelOrderAsync(long orderNumber, bool syncToErp = true)
    {
        try
        {
            using var response = await _http.PostAsync($"api/purchaseorders/{orderNumber}/cancel?syncToErp={syncToErp.ToString().ToLowerInvariant()}", null);
            if (!response.IsSuccessStatusCode)
            {
                return (false, await ApiErrorMessage.ReadAsync(response));
            }

            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, $"Failed to cancel PO #{orderNumber}: {ex.Message}");
        }
    }
}
