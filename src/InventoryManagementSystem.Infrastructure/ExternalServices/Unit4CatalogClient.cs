using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using InventoryManagementSystem.Application.Common;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Application.Interfaces;
using InventoryManagementSystem.Domain.Common;

namespace InventoryManagementSystem.Infrastructure.ExternalServices;

/// <summary>
/// HTTP client for reading Unit4 Business World catalog, product groups, stock levels, and purchase prices.
/// </summary>
public class Unit4CatalogClient : IUnit4CatalogClient
{
    private readonly HttpClient _httpClient;
    private readonly Unit4Settings _settings;
    private readonly IUnit4SessionContext _sessionContext;
    private readonly ILogger<Unit4CatalogClient> _logger;
    private readonly JsonSerializerOptions _jsonOptions;

    public Unit4CatalogClient(
        HttpClient httpClient,
        IOptions<Unit4Settings> settings,
        IUnit4SessionContext sessionContext,
        ILogger<Unit4CatalogClient> logger)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _settings = settings?.Value ?? throw new ArgumentNullException(nameof(settings));
        _sessionContext = sessionContext ?? throw new ArgumentNullException(nameof(sessionContext));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        if (!string.IsNullOrWhiteSpace(_settings.BaseUrl))
        {
            var baseUri = _settings.BaseUrl.EndsWith("/") ? _settings.BaseUrl : _settings.BaseUrl + "/";
            _httpClient.BaseAddress = new Uri(baseUri);
        }

        _httpClient.DefaultRequestHeaders.Accept.Clear();
        _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public Task<Result<IReadOnlyList<Unit4ProductGroupInfoDto>>> GetProductGroupsAsync(
        CancellationToken cancellationToken = default)
        => GetPagedObjectsAsync<Unit4ProductGroupInfoDto>("v1/objects/product-groups-info", null, 500, 5, cancellationToken);

    public async Task<Result<IReadOnlyList<Unit4ProductObjectDto>>> GetProductsAsync(
        string? productGroup = null,
        string? warehouse = null,
        bool onlyActive = true,
        CancellationToken cancellationToken = default)
    {
        var filters = new List<string>();
        if (onlyActive)
        {
            filters.Add("status eq 'N'");
        }

        if (!string.IsNullOrWhiteSpace(productGroup))
        {
            filters.Add($"productGroup eq '{EscapeODataLiteral(productGroup.Trim())}'");
        }

        var filter = filters.Count > 0 ? string.Join(" and ", filters) : null;
        var result = await GetPagedObjectsAsync<Unit4ProductObjectDto>("v1/objects/products", filter, 500, 3, cancellationToken);

        if (result.IsFailure || string.IsNullOrWhiteSpace(warehouse))
        {
            return result;
        }

        var wh = warehouse.Trim();
        var filtered = result.Value!
            .Where(p => string.Equals(p.InventoryInformation?.Warehouse, wh, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return Result.Success<IReadOnlyList<Unit4ProductObjectDto>>(filtered);
    }

    public async Task<Result<Unit4ProductObjectDto>> GetProductByIdAsync(
        string productId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(productId))
        {
            return Result.Failure<Unit4ProductObjectDto>("Product ID is required.");
        }

        var filter = $"productId eq '{EscapeODataLiteral(productId.Trim())}'";
        var result = await GetPagedObjectsAsync<Unit4ProductObjectDto>("v1/objects/products", filter, 10, 1, cancellationToken);
        if (result.IsFailure)
        {
            return Result<Unit4ProductObjectDto>.Failure(result.ErrorMessage ?? "Unit4 product lookup failed.", result.ErrorCode);
        }

        var match = result.Value!.FirstOrDefault();
        return match != null
            ? Result.Success(match)
            : Result<Unit4ProductObjectDto>.Failure($"Product '{productId}' was not found in Unit4 ERP.", "not_found");
    }

    public Task<Result<IReadOnlyList<Unit4StockLevelDto>>> GetStockLevelsAsync(
        string? warehouse = null,
        CancellationToken cancellationToken = default)
    {
        var filter = !string.IsNullOrWhiteSpace(warehouse)
            ? $"warehouse eq '{EscapeODataLiteral(warehouse.Trim())}'"
            : null;

        return GetPagedObjectsAsync<Unit4StockLevelDto>("v1/objects/stock-levels", filter, 500, 3, cancellationToken);
    }

    public Task<Result<IReadOnlyList<Unit4PurchasePriceDto>>> GetPurchasePricesAsync(
        string? productId = null,
        string? supplierId = null,
        int maxPages = 1,
        CancellationToken cancellationToken = default)
    {
        var filters = new List<string>();
        if (!string.IsNullOrWhiteSpace(productId))
        {
            filters.Add($"supplierProduct eq '{EscapeODataLiteral(productId.Trim())}'");
        }

        if (!string.IsNullOrWhiteSpace(supplierId))
        {
            filters.Add($"supplierId eq '{EscapeODataLiteral(supplierId.Trim())}'");
        }

        var filter = filters.Count > 0 ? string.Join(" and ", filters) : null;
        return GetPagedObjectsAsync<Unit4PurchasePriceDto>("v1/objects/purchase-prices", filter, 500, Math.Max(1, maxPages), cancellationToken);
    }

    private async Task<Result<IReadOnlyList<T>>> GetPagedObjectsAsync<T>(
        string relativePath,
        string? odataFilter,
        int pageSize,
        int maxPages,
        CancellationToken cancellationToken)
    {
        try
        {
            var company = GetCompanyId();
            if (string.IsNullOrWhiteSpace(company))
            {
                return Result<IReadOnlyList<T>>.Failure("Unit4 client/company code is not configured.");
            }

            if (_httpClient.BaseAddress == null)
            {
                return Result<IReadOnlyList<T>>.Failure("Unit4 BaseUrl is not configured.");
            }

            var collected = new List<T>();

            for (var page = 0; page < maxPages; page++)
            {
                var offset = page * pageSize;
                var query = new List<string>
                {
                    $"companyId={Uri.EscapeDataString(company)}",
                    $"offset={offset}",
                    $"limit={pageSize}"
                };

                if (!string.IsNullOrWhiteSpace(odataFilter))
                {
                    query.Add($"filter={Uri.EscapeDataString(odataFilter)}");
                }

                var requestUrl = $"{relativePath}?{string.Join("&", query)}";
                using var request = new HttpRequestMessage(HttpMethod.Get, requestUrl);
                ApplyAuthHeaders(request, company);

                _logger.LogInformation("Querying Unit4 catalog endpoint: {Url}", requestUrl);
                using var response = await _httpClient.SendAsync(request, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                {
                    return Result<IReadOnlyList<T>>.Failure("Unit4 ERP authentication failed or session expired. Please sign in again.", ((int)response.StatusCode).ToString());
                }

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Unit4 catalog request {Url} failed with {StatusCode}: {Body}", requestUrl, response.StatusCode, body);
                    return Result<IReadOnlyList<T>>.Failure($"Unit4 ERP returned {(int)response.StatusCode} ({response.StatusCode}).", ((int)response.StatusCode).ToString());
                }

                var batch = JsonSerializer.Deserialize<List<T>>(body, _jsonOptions) ?? new List<T>();
                collected.AddRange(batch);

                if (batch.Count < pageSize)
                {
                    break;
                }
            }

            return Result.Success<IReadOnlyList<T>>(collected);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "Timed out querying Unit4 endpoint {Path}", relativePath);
            return Result<IReadOnlyList<T>>.Failure($"Unit4 ERP request to '{relativePath}' timed out.", "timeout");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error querying Unit4 endpoint {Path}", relativePath);
            return Result<IReadOnlyList<T>>.Failure($"Failed to connect to Unit4 ERP: {ex.Message}");
        }
    }

    private string GetCompanyId()
    {
        if (_sessionContext.IsAuthenticated && !string.IsNullOrWhiteSpace(_sessionContext.Client))
        {
            return _sessionContext.Client.Trim();
        }

        return _settings.CompanyId?.Trim() ?? string.Empty;
    }

    private void ApplyAuthHeaders(HttpRequestMessage request, string company)
    {
        if (_sessionContext.IsAuthenticated &&
            !string.IsNullOrWhiteSpace(_sessionContext.Username) &&
            !string.IsNullOrWhiteSpace(_sessionContext.Password))
        {
            var authString = $"{_sessionContext.Username}:{_sessionContext.Password}";
            var authBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(authString));
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", authBase64);
        }

        if (!string.IsNullOrWhiteSpace(company))
        {
            request.Headers.Remove("client");
            request.Headers.Add("client", company);
            request.Headers.Remove("U4-Client");
            request.Headers.Add("U4-Client", company);
        }
    }

    private static string EscapeODataLiteral(string value) => value.Replace("'", "''");
}
