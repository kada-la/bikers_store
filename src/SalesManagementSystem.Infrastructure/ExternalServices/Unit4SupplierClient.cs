using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SalesManagementSystem.Application.Common;
using SalesManagementSystem.Application.DTOs;
using SalesManagementSystem.Application.Interfaces;
using SalesManagementSystem.Domain.Common;

namespace SalesManagementSystem.Infrastructure.ExternalServices;

public class Unit4SupplierClient : IUnit4SupplierClient
{
    private readonly HttpClient _httpClient;
    private readonly Unit4Settings _settings;
    private readonly IUnit4SessionContext _sessionContext;
    private readonly ILogger<Unit4SupplierClient> _logger;
    private readonly JsonSerializerOptions _jsonOptions;

    public Unit4SupplierClient(
        HttpClient httpClient,
        IOptions<Unit4Settings> settings,
        IUnit4SessionContext sessionContext,
        ILogger<Unit4SupplierClient> logger)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _settings = settings?.Value ?? throw new ArgumentNullException(nameof(settings));
        _sessionContext = sessionContext ?? throw new ArgumentNullException(nameof(sessionContext));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        if (!string.IsNullOrWhiteSpace(_settings.BaseUrl))
        {
            var baseUri = _settings.BaseUrl.EndsWith("/") ? _settings.BaseUrl : _settings.BaseUrl + "/";
            _httpClient.BaseAddress = new Uri(baseUri);
        }

        _httpClient.DefaultRequestHeaders.Accept.Clear();
        _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    private (string username, string password, string client) GetEffectiveCredentials()
    {
        var username = _sessionContext?.IsAuthenticated == true && !string.IsNullOrWhiteSpace(_sessionContext.Username)
            ? _sessionContext.Username
            : _settings.Username;

        var password = _sessionContext?.IsAuthenticated == true && !string.IsNullOrWhiteSpace(_sessionContext.Password)
            ? _sessionContext.Password
            : _settings.Password;

        var client = _sessionContext?.IsAuthenticated == true && !string.IsNullOrWhiteSpace(_sessionContext.Client)
            ? _sessionContext.Client
            : (!string.IsNullOrWhiteSpace(_settings.Client) ? _settings.Client : "GG");

        return (username ?? string.Empty, password ?? string.Empty, client ?? "GG");
    }

    private void ApplyAuthHeaders(HttpRequestMessage request, string? overrideCompanyId = null)
    {
        var (username, password, client) = GetEffectiveCredentials();

        if (!string.IsNullOrWhiteSpace(username) && !string.IsNullOrWhiteSpace(password))
        {
            var authString = $"{username}:{password}";
            var authBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(authString));
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", authBase64);
        }

        var effectiveClient = !string.IsNullOrWhiteSpace(overrideCompanyId) ? overrideCompanyId : client;
        if (!string.IsNullOrWhiteSpace(effectiveClient))
        {
            request.Headers.Remove("client");
            request.Headers.Add("client", effectiveClient);
            request.Headers.Remove("U4-Client");
            request.Headers.Add("U4-Client", effectiveClient);
        }
    }

    private string GetCompanyId(string? overrideCompanyId = null)
    {
        if (!string.IsNullOrWhiteSpace(overrideCompanyId))
        {
            return overrideCompanyId;
        }

        var (_, _, client) = GetEffectiveCredentials();
        return !string.IsNullOrWhiteSpace(_settings.CompanyId)
            ? _settings.CompanyId
            : client;
    }

    public async Task<Result<bool>> ValidateCredentialsAsync(string username, string password, string? client = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var effectiveClient = !string.IsNullOrWhiteSpace(client)
                ? client.Trim()
                : (!string.IsNullOrWhiteSpace(_settings.Client) ? _settings.Client : "GG");

            var testUrl = $"v1/suppliers/1000?companyId={Uri.EscapeDataString(effectiveClient)}";

            using var request = new HttpRequestMessage(HttpMethod.Get, testUrl);
            var authString = $"{username.Trim()}:{password}";
            var authBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(authString));
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", authBase64);
            request.Headers.Add("client", effectiveClient);
            request.Headers.Add("U4-Client", effectiveClient);

            _logger.LogInformation("Testing Unit4 credentials for user '{User}' in client '{Client}'", username, effectiveClient);
            using var response = await _httpClient.SendAsync(request, cancellationToken);

            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized ||
                response.StatusCode == System.Net.HttpStatusCode.Forbidden)
            {
                return Result<bool>.Failure("Invalid Unit4 username, password, or client company code.");
            }

            // Any non-401/403 status (e.g. 200 OK or 404 Entity Not Found in company) indicates valid Unit4 Basic Auth credentials
            return Result.Success(true);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return Result<bool>.Failure("Unit4 authentication request timed out. Please check network connection.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception while validating Unit4 credentials for user '{Username}'", username);
            return Result<bool>.Failure($"Could not connect to Unit4 ERP: {ex.Message}");
        }
    }

    public async Task<Result<Unit4SupplierDto>> CreateSupplierAsync(Unit4SupplierDto dto, CancellationToken cancellationToken = default)
    {
        try
        {
            var companyId = GetCompanyId(dto.CompanyId);
            if (string.IsNullOrWhiteSpace(dto.CompanyId))
            {
                dto.CompanyId = companyId;
            }

            const string requestUrl = "v1/suppliers";
            using var request = new HttpRequestMessage(HttpMethod.Post, requestUrl)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(dto, _jsonOptions),
                    Encoding.UTF8,
                    "application/json")
            };

            ApplyAuthHeaders(request, companyId);

            _logger.LogInformation("Sending POST request to Unit4 ERP: {Url} for supplier '{SupplierName}'", requestUrl, dto.SupplierName);
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var created = JsonSerializer.Deserialize<Unit4SupplierDto>(responseBody, _jsonOptions) ?? dto;
                return Result.Success(created);
            }

            _logger.LogWarning("Unit4 ERP CreateSupplier failed with status {StatusCode}: {ResponseBody}", response.StatusCode, responseBody);
            return Result<Unit4SupplierDto>.Failure(
                $"Unit4 ERP returned {(int)response.StatusCode} ({response.StatusCode}): {responseBody}",
                ((int)response.StatusCode).ToString());
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "Timed out calling Unit4 ERP CreateSupplier for '{SupplierName}'", dto.SupplierName);
            return Result<Unit4SupplierDto>.Failure("Unit4 ERP supplier creation request timed out.", "timeout");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception while calling Unit4 ERP CreateSupplier for '{SupplierName}'", dto.SupplierName);
            return Result.Failure<Unit4SupplierDto>($"Failed to connect to Unit4 ERP: {ex.Message}");
        }
    }

    public async Task<Result<Unit4SupplierDto>> GetSupplierAsync(string supplierId, string? companyId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var company = GetCompanyId(companyId);
            var requestUrl = string.IsNullOrWhiteSpace(company)
                ? $"v1/suppliers/{Uri.EscapeDataString(supplierId)}"
                : $"v1/suppliers/{Uri.EscapeDataString(supplierId)}?companyId={Uri.EscapeDataString(company)}";

            using var request = new HttpRequestMessage(HttpMethod.Get, requestUrl);
            ApplyAuthHeaders(request, company);

            _logger.LogInformation("Sending GET request to Unit4 ERP: {Url}", requestUrl);
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var supplier = JsonSerializer.Deserialize<Unit4SupplierDto>(responseBody, _jsonOptions);
                return supplier != null
                    ? Result.Success(supplier)
                    : Result.Failure<Unit4SupplierDto>("Failed to deserialize Unit4 ERP supplier response.");
            }

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return Result<Unit4SupplierDto>.Failure($"Supplier '{supplierId}' not found in Unit4 ERP.", "not_found");
            }

            return Result<Unit4SupplierDto>.Failure(
                $"Unit4 ERP error {(int)response.StatusCode}: {responseBody}",
                ((int)response.StatusCode).ToString());
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "Timed out calling Unit4 ERP GetSupplier for '{SupplierId}'", supplierId);
            return Result<Unit4SupplierDto>.Failure("Unit4 ERP supplier lookup request timed out.", "timeout");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception while calling Unit4 ERP GetSupplier for '{SupplierId}'", supplierId);
            return Result.Failure<Unit4SupplierDto>($"Failed to connect to Unit4 ERP: {ex.Message}");
        }
    }

    public async Task<Result> CloseSupplierAsync(string supplierId, string? companyId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var company = GetCompanyId(companyId);
            var requestUrl = string.IsNullOrWhiteSpace(company)
                ? $"v1/suppliers/{Uri.EscapeDataString(supplierId)}"
                : $"v1/suppliers/{Uri.EscapeDataString(supplierId)}?companyId={Uri.EscapeDataString(company)}";

            using var request = new HttpRequestMessage(HttpMethod.Delete, requestUrl);
            ApplyAuthHeaders(request, company);

            _logger.LogInformation("Sending DELETE (Close) request to Unit4 ERP: {Url}", requestUrl);
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                return Result.Success();
            }

            return Result.Failure($"Unit4 ERP close failed with status {(int)response.StatusCode}: {responseBody}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "Timed out calling Unit4 ERP CloseSupplier for '{SupplierId}'", supplierId);
            return Result.Failure("Unit4 ERP supplier close request timed out.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception while calling Unit4 ERP CloseSupplier for '{SupplierId}'", supplierId);
            return Result.Failure($"Failed to connect to Unit4 ERP: {ex.Message}");
        }
    }

    public async Task<Result<IReadOnlyList<Unit4SupplierDto>>> SearchSuppliersAsync(string? filter = null, int offset = 0, int limit = 50, CancellationToken cancellationToken = default)
    {
        try
        {
            var company = GetCompanyId();
            var queryParams = new List<string>
            {
                $"offset={offset}",
                $"limit={limit}"
            };

            if (!string.IsNullOrWhiteSpace(company))
            {
                queryParams.Add($"companyId={Uri.EscapeDataString(company)}");
            }

            if (!string.IsNullOrWhiteSpace(filter))
            {
                queryParams.Add($"filter={Uri.EscapeDataString(filter)}");
            }

            var requestUrl = $"v1/objects/suppliers?{string.Join("&", queryParams)}";
            using var request = new HttpRequestMessage(HttpMethod.Get, requestUrl);
            ApplyAuthHeaders(request, company);

            _logger.LogInformation("Sending GET request to Unit4 ERP objects: {Url}", requestUrl);

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var list = JsonSerializer.Deserialize<List<Unit4SupplierDto>>(responseBody, _jsonOptions) ?? new List<Unit4SupplierDto>();
                return Result.Success<IReadOnlyList<Unit4SupplierDto>>(list);
            }

            return Result<IReadOnlyList<Unit4SupplierDto>>.Failure(
                $"Unit4 ERP search error {(int)response.StatusCode}: {responseBody}",
                ((int)response.StatusCode).ToString());
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "Timed out calling Unit4 ERP SearchSuppliers");
            return Result<IReadOnlyList<Unit4SupplierDto>>.Failure("Unit4 ERP supplier list request timed out.", "timeout");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception while calling Unit4 ERP SearchSuppliers");
            return Result.Failure<IReadOnlyList<Unit4SupplierDto>>($"Failed to connect to Unit4 ERP: {ex.Message}");
        }
    }
}
