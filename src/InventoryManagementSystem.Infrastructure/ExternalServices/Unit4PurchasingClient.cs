using System;
using System.Collections.Generic;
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
/// HTTP client for Unit4 Business World Purchase Orders and Requisitions endpoints.
/// </summary>
public class Unit4PurchasingClient : IUnit4PurchasingClient
{
    private readonly HttpClient _httpClient;
    private readonly Unit4Settings _settings;
    private readonly IUnit4SessionContext _sessionContext;
    private readonly ILogger<Unit4PurchasingClient> _logger;
    private readonly JsonSerializerOptions _jsonOptions;

    public Unit4PurchasingClient(
        HttpClient httpClient,
        IOptions<Unit4Settings> settings,
        IUnit4SessionContext sessionContext,
        ILogger<Unit4PurchasingClient> logger)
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

    public Task<Result<IReadOnlyList<Unit4PurchaseOrderDto>>> GetPurchaseOrdersAsync(
        int offset = 0,
        int limit = 25,
        string? orderBy = "orderNumber desc",
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>
        {
            $"offset={Math.Max(0, offset)}",
            $"limit={Math.Clamp(limit, 1, 100)}"
        };
        if (!string.IsNullOrWhiteSpace(orderBy))
        {
            query.Add($"orderBy={Uri.EscapeDataString(orderBy)}");
        }

        return SendListGetAsync<Unit4PurchaseOrderDto>("v1/objects/purchase-orders", query, cancellationToken);
    }

    public Task<Result<IReadOnlyList<Unit4PurchaseOrderQueryDto>>> GetStorePurchaseOrderLinesAsync(
        string warehouse = "STORE1",
        int offset = 0,
        int limit = 50,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>
        {
            $"offset={Math.Max(0, offset)}",
            $"limit={Math.Clamp(limit, 1, 200)}",
            $"orderBy={Uri.EscapeDataString("orderNumber desc")}"
        };

        if (!string.IsNullOrWhiteSpace(warehouse))
        {
            query.Add($"filter={Uri.EscapeDataString($"warehouse eq '{EscapeODataLiteral(warehouse.Trim())}'")}");
        }

        return SendListGetAsync<Unit4PurchaseOrderQueryDto>("v1/query/purchase-orders", query, cancellationToken);
    }

    public async Task<Result<Unit4PurchaseOrderDto>> GetPurchaseOrderByNumberAsync(
        long orderNumber,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var company = GetCompanyId();
            if (string.IsNullOrWhiteSpace(company))
                return Result<Unit4PurchaseOrderDto>.Failure("Unit4 client/company code is not configured.");

            if (_httpClient.BaseAddress == null)
                return Result<Unit4PurchaseOrderDto>.Failure("Unit4 BaseUrl is not configured.");

            var requestUrl = $"v1/purchase-orders/{orderNumber}?companyId={Uri.EscapeDataString(company)}";
            using var request = new HttpRequestMessage(HttpMethod.Get, requestUrl);
            ApplyAuthHeaders(request, company);

            _logger.LogInformation("Fetching Unit4 Purchase Order #{OrderNumber}: {Url}", orderNumber, requestUrl);
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                return Result<Unit4PurchaseOrderDto>.Failure("Unit4 ERP authentication failed or session expired.", ((int)response.StatusCode).ToString());

            if (response.StatusCode == HttpStatusCode.NotFound)
                return Result<Unit4PurchaseOrderDto>.Failure($"Purchase Order #{orderNumber} was not found in Unit4 ERP.", "not_found");

            if (!response.IsSuccessStatusCode)
                return Result<Unit4PurchaseOrderDto>.Failure($"Unit4 ERP returned {(int)response.StatusCode}: {body}", ((int)response.StatusCode).ToString());

            var po = JsonSerializer.Deserialize<Unit4PurchaseOrderDto>(body, _jsonOptions);
            return po != null
                ? Result.Success(po)
                : Result<Unit4PurchaseOrderDto>.Failure("Failed to deserialize Unit4 Purchase Order payload.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "Timed out fetching Unit4 PO #{OrderNumber}", orderNumber);
            return Result<Unit4PurchaseOrderDto>.Failure($"Timed out fetching Purchase Order #{orderNumber} from Unit4 ERP.", "timeout");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching Unit4 PO #{OrderNumber}", orderNumber);
            return Result<Unit4PurchaseOrderDto>.Failure($"Failed to connect to Unit4 ERP: {ex.Message}");
        }
    }

    public async Task<Result<Unit4PurchaseOrderDto>> CreatePurchaseOrderAsync(
        Unit4PurchaseOrderDto dto,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var company = GetCompanyId();
            if (string.IsNullOrWhiteSpace(company))
                return Result<Unit4PurchaseOrderDto>.Failure("Unit4 client/company code is not configured.");

            if (_httpClient.BaseAddress == null)
                return Result<Unit4PurchaseOrderDto>.Failure("Unit4 BaseUrl is not configured.");

            dto.CompanyId = string.IsNullOrWhiteSpace(dto.CompanyId) ? company : dto.CompanyId;
            dto.OrderBuyerInformation ??= new Unit4OrderBuyerDto { BuyerCompanyId = company };
            if (string.IsNullOrWhiteSpace(dto.OrderBuyerInformation.BuyerCompanyId))
                dto.OrderBuyerInformation.BuyerCompanyId = company;

            const string requestUrl = "v1/purchase-orders";
            using var request = new HttpRequestMessage(HttpMethod.Post, requestUrl)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(dto, _jsonOptions),
                    Encoding.UTF8,
                    "application/json")
            };
            ApplyAuthHeaders(request, company);

            _logger.LogInformation("Submitting Purchase Order to Unit4 ERP ({Url}) for Supplier {SupplierId}", requestUrl, dto.SupplierId);
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                return Result<Unit4PurchaseOrderDto>.Failure("Unit4 ERP authentication failed or user lacks PO creation permissions.", ((int)response.StatusCode).ToString());

            if (response.IsSuccessStatusCode)
            {
                var created = JsonSerializer.Deserialize<Unit4PurchaseOrderDto>(body, _jsonOptions) ?? dto;
                return Result.Success(created);
            }

            _logger.LogWarning("Unit4 POST v1/purchase-orders returned {StatusCode}: {Body}", response.StatusCode, body);
            return Result<Unit4PurchaseOrderDto>.Failure(
                $"Unit4 ERP returned {(int)response.StatusCode} ({response.StatusCode}): {body}",
                ((int)response.StatusCode).ToString());
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "Timed out creating PO in Unit4 ERP");
            return Result<Unit4PurchaseOrderDto>.Failure("Unit4 ERP Purchase Order creation timed out.", "timeout");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception creating PO in Unit4 ERP");
            return Result<Unit4PurchaseOrderDto>.Failure($"Failed to connect to Unit4 ERP: {ex.Message}");
        }
    }

    public async Task<Result> CancelPurchaseOrderAsync(
        long orderNumber,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var company = GetCompanyId();
            if (string.IsNullOrWhiteSpace(company))
                return Result.Failure("Unit4 client/company code is not configured.");

            if (_httpClient.BaseAddress == null)
                return Result.Failure("Unit4 BaseUrl is not configured.");

            var requestUrl = $"v1/purchase-orders/{orderNumber}?companyId={Uri.EscapeDataString(company)}";
            using var request = new HttpRequestMessage(HttpMethod.Delete, requestUrl);
            ApplyAuthHeaders(request, company);

            _logger.LogInformation("Closing/cancelling Unit4 PO #{OrderNumber}: {Url}", orderNumber, requestUrl);
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
                return Result.Success();

            return Result.Failure($"Unit4 ERP returned {(int)response.StatusCode} ({response.StatusCode}): {body}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return Result.Failure("Unit4 ERP Purchase Order cancellation timed out.");
        }
        catch (Exception ex)
        {
            return Result.Failure($"Failed to connect to Unit4 ERP: {ex.Message}");
        }
    }

    public Task<Result<IReadOnlyList<Unit4RequisitionObjectDto>>> GetRecentRequisitionsAsync(
        long minOrderNumber = 18022650,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        // Always include lower bound filter on orderNumber so Unit4 executes an index seek and never times out.
        var safeMin = minOrderNumber > 0 ? minOrderNumber : 18022650L;
        var query = new List<string>
        {
            $"filter={Uri.EscapeDataString($"orderNumber ge {safeMin}")}",
            $"orderBy={Uri.EscapeDataString("orderNumber desc")}",
            $"limit={Math.Clamp(limit, 1, 50)}"
        };

        return SendListGetAsync<Unit4RequisitionObjectDto>("v1/objects/requisitions", query, cancellationToken);
    }

    public async Task<Result<Unit4RequisitionCreateDto>> CreateRequisitionAsync(
        Unit4RequisitionCreateDto dto,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var company = GetCompanyId();
            if (string.IsNullOrWhiteSpace(company))
                return Result<Unit4RequisitionCreateDto>.Failure("Unit4 client/company code is not configured.");

            if (_httpClient.BaseAddress == null)
                return Result<Unit4RequisitionCreateDto>.Failure("Unit4 BaseUrl is not configured.");

            dto.CompanyId = string.IsNullOrWhiteSpace(dto.CompanyId) ? company : dto.CompanyId;

            const string requestUrl = "v1/me/purchasing/requisitions";
            using var request = new HttpRequestMessage(HttpMethod.Post, requestUrl)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(dto, _jsonOptions),
                    Encoding.UTF8,
                    "application/json")
            };
            ApplyAuthHeaders(request, company);

            _logger.LogInformation("Submitting Requisition '{Name}' to Unit4 ERP ({Url})", dto.RequisitionName, requestUrl);
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                return Result<Unit4RequisitionCreateDto>.Failure("Unit4 ERP authentication failed or user lacks Requisition permissions.", ((int)response.StatusCode).ToString());

            if (response.IsSuccessStatusCode)
            {
                var created = JsonSerializer.Deserialize<Unit4RequisitionCreateDto>(body, _jsonOptions) ?? dto;
                return Result.Success(created);
            }

            return Result<Unit4RequisitionCreateDto>.Failure(
                $"Unit4 ERP returned {(int)response.StatusCode} ({response.StatusCode}): {body}",
                ((int)response.StatusCode).ToString());
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return Result<Unit4RequisitionCreateDto>.Failure("Unit4 ERP Requisition submission timed out.", "timeout");
        }
        catch (Exception ex)
        {
            return Result<Unit4RequisitionCreateDto>.Failure($"Failed to connect to Unit4 ERP: {ex.Message}");
        }
    }

    private async Task<Result<IReadOnlyList<T>>> SendListGetAsync<T>(
        string relativePath,
        List<string> queryParts,
        CancellationToken cancellationToken)
    {
        try
        {
            var company = GetCompanyId();
            if (string.IsNullOrWhiteSpace(company))
                return Result<IReadOnlyList<T>>.Failure("Unit4 client/company code is not configured.");

            if (_httpClient.BaseAddress == null)
                return Result<IReadOnlyList<T>>.Failure("Unit4 BaseUrl is not configured.");

            queryParts.Insert(0, $"companyId={Uri.EscapeDataString(company)}");
            var requestUrl = $"{relativePath}?{string.Join("&", queryParts)}";

            using var request = new HttpRequestMessage(HttpMethod.Get, requestUrl);
            ApplyAuthHeaders(request, company);

            _logger.LogInformation("Querying Unit4 purchasing endpoint: {Url}", requestUrl);
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                return Result<IReadOnlyList<T>>.Failure("Unit4 ERP authentication failed or session expired. Please sign in again.", ((int)response.StatusCode).ToString());

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Unit4 purchasing request {Url} failed with {StatusCode}: {Body}", requestUrl, response.StatusCode, body);
                return Result<IReadOnlyList<T>>.Failure($"Unit4 ERP returned {(int)response.StatusCode} ({response.StatusCode}).", ((int)response.StatusCode).ToString());
            }

            var items = JsonSerializer.Deserialize<List<T>>(body, _jsonOptions) ?? new List<T>();
            return Result.Success<IReadOnlyList<T>>(items);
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
