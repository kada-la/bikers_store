using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using InventoryManagementSystem.Application.Common;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Application.Interfaces;
using InventoryManagementSystem.Domain.Common;

namespace InventoryManagementSystem.Infrastructure.ExternalServices;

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
            : string.Empty;

        var password = _sessionContext?.IsAuthenticated == true && !string.IsNullOrWhiteSpace(_sessionContext.Password)
            ? _sessionContext.Password
            : string.Empty;

        var client = _sessionContext?.IsAuthenticated == true && !string.IsNullOrWhiteSpace(_sessionContext.Client)
            ? _sessionContext.Client
            : _settings.CompanyId;

        return (username ?? string.Empty, password ?? string.Empty, client ?? string.Empty);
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
                : _settings.CompanyId.Trim();

            if (string.IsNullOrWhiteSpace(effectiveClient))
            {
                return Result<bool>.Failure("Unit4 client/company code is not configured.");
            }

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
            var reportId = _settings.SupplierReportId?.Trim();
            if (string.IsNullOrWhiteSpace(reportId))
            {
                return Result<IReadOnlyList<Unit4SupplierDto>>.Failure("Unit4__SupplierReportId is not configured in environment variables.");
            }

            var queryParams = new List<string>
            {
                $"limit={limit}",
                $"offset={offset}"
            };

            if (!string.IsNullOrWhiteSpace(company))
            {
                queryParams.Insert(0, $"companyId={Uri.EscapeDataString(company)}");
            }

            var requestUrl = $"v1/informationbrowser/reports/{reportId}/results?{string.Join("&", queryParams)}";
            using var request = new HttpRequestMessage(HttpMethod.Get, requestUrl);
            ApplyAuthHeaders(request, company);

            _logger.LogInformation("Sending GET request to Unit4 ERP Information Browser Report {ReportId}: {Url}", reportId, requestUrl);

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var reportResult = JsonSerializer.Deserialize<Unit4InformationBrowserReportResult>(responseBody, _jsonOptions);
                if (reportResult == null || reportResult.Result == null || reportResult.Result.Count == 0)
                {
                    return Result.Success<IReadOnlyList<Unit4SupplierDto>>(Array.Empty<Unit4SupplierDto>());
                }

                var list = ParseReportSuppliers(reportResult, company);
                return Result.Success<IReadOnlyList<Unit4SupplierDto>>(list);
            }

            _logger.LogWarning("Unit4 ERP Report {ReportId} returned status {StatusCode}: {ResponseBody}", reportId, response.StatusCode, responseBody);
            return Result<IReadOnlyList<Unit4SupplierDto>>.Failure(
                $"Unit4 ERP report error {(int)response.StatusCode}: {responseBody}",
                ((int)response.StatusCode).ToString());
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "Timed out calling Unit4 ERP Report {ReportId}", _settings.SupplierReportId);
            return Result<IReadOnlyList<Unit4SupplierDto>>.Failure("Unit4 ERP supplier list request timed out.", "timeout");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception while calling Unit4 ERP Report {ReportId}", _settings.SupplierReportId);
            return Result.Failure<IReadOnlyList<Unit4SupplierDto>>($"Failed to connect to Unit4 ERP: {ex.Message}");
        }
    }

    public async Task<Result<IReadOnlyList<CodeDescriptionOption>>> GetSupplierGroupsAsync(string? companyId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var company = GetCompanyId(companyId);
            if (string.IsNullOrWhiteSpace(company))
            {
                return Result<IReadOnlyList<CodeDescriptionOption>>.Failure("Unit4 client/company code is not configured.");
            }

            var requestUrl = $"v1/objects/supplier-groups?companyId={Uri.EscapeDataString(company)}";
            using var request = new HttpRequestMessage(HttpMethod.Get, requestUrl);
            ApplyAuthHeaders(request, company);

            _logger.LogInformation("Fetching live Unit4 ERP supplier groups: {Url}", requestUrl);

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var groups = JsonSerializer.Deserialize<List<Unit4SupplierGroupDto>>(responseBody, _jsonOptions)
                    ?? new List<Unit4SupplierGroupDto>();

                var options = groups
                    .Where(g => !string.IsNullOrWhiteSpace(g.SupplierGroupId))
                    .Select(g =>
                    {
                        var code = g.SupplierGroupId!.Trim();
                        var desc = g.Description?.Trim() ?? string.Empty;
                        var display = string.IsNullOrWhiteSpace(desc) ? code : $"{code} - {desc}";
                        return new CodeDescriptionOption(code, desc, display);
                    })
                    .OrderByDescending(o => o.Code.Equals("CM", StringComparison.OrdinalIgnoreCase))
                    .ThenBy(o => o.Code, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                return Result.Success<IReadOnlyList<CodeDescriptionOption>>(options);
            }

            _logger.LogWarning("Unit4 ERP supplier groups request returned status {StatusCode}: {ResponseBody}", response.StatusCode, responseBody);
            return Result<IReadOnlyList<CodeDescriptionOption>>.Failure(
                $"Unit4 ERP error {(int)response.StatusCode}: {responseBody}",
                ((int)response.StatusCode).ToString());
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "Timed out calling Unit4 ERP GetSupplierGroups");
            return Result<IReadOnlyList<CodeDescriptionOption>>.Failure("Unit4 ERP supplier groups request timed out.", "timeout");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception while calling Unit4 ERP GetSupplierGroups");
            return Result<IReadOnlyList<CodeDescriptionOption>>.Failure($"Failed to connect to Unit4 ERP: {ex.Message}");
        }
    }

    private static IReadOnlyList<Unit4SupplierDto> ParseReportSuppliers(Unit4InformationBrowserReportResult report, string? defaultCompany)
    {
        if (report.Result == null || report.Result.Count == 0)
            return Array.Empty<Unit4SupplierDto>();

        var fields = report.Fields ?? new List<Unit4InformationBrowserField>();

        // Dynamically discover column indexes based on publicPath
        int? supplierIdIdx = FindFieldIndex(fields, "supplierId");
        int? supplierNameIdx = FindFieldIndex(fields, "supplierName", "name");
        int? streetAddressIdx = FindFieldIndex(fields, "streetAddress", "address");
        int? placeIdx = FindFieldIndex(fields, "place", "city");
        int? companyIdIdx = FindFieldIndex(fields, "companyId");
        int? postcodeIdx = FindFieldIndex(fields, "postcode", "postalCode");
        int? countryCodeIdx = FindFieldIndex(fields, "countryCode", "country");
        int? emailIdx = FindFieldIndex(fields, "email", "eMail");
        int? telephoneIdx = FindFieldIndex(fields, "telephone", "phone", "telephone1");
        int? statusIdx = FindFieldIndex(fields, "status");
        int? supplierGroupIdx = FindFieldIndex(fields, "supplierGroupId", "supplierGroup");

        // Fallbacks for standard report column positions if publicPath was omitted or varied
        supplierIdIdx ??= 1;
        supplierNameIdx ??= 2;
        streetAddressIdx ??= 5;
        placeIdx ??= 6;
        companyIdIdx ??= 7;

        var map = new Dictionary<string, Unit4SupplierDto>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in report.Result)
        {
            var id = GetStringValue(row, supplierIdIdx);
            if (string.IsNullOrWhiteSpace(id))
                continue;

            var name = GetStringValue(row, supplierNameIdx);
            var street = GetStringValue(row, streetAddressIdx);
            var place = GetStringValue(row, placeIdx);
            var company = GetStringValue(row, companyIdIdx) ?? defaultCompany;
            var postcode = GetStringValue(row, postcodeIdx);
            var country = GetStringValue(row, countryCodeIdx);
            var email = GetStringValue(row, emailIdx);
            var phone = GetStringValue(row, telephoneIdx);
            var status = GetStringValue(row, statusIdx) ?? "N";
            var group = GetStringValue(row, supplierGroupIdx);

            if (!map.TryGetValue(id, out var supplier))
            {
                supplier = new Unit4SupplierDto
                {
                    SupplierId = id,
                    SupplierName = !string.IsNullOrWhiteSpace(name) ? name : id,
                    FlatAddress = street,
                    FlatCity = place,
                    CompanyId = company,
                    Status = status,
                    CountryCode = country ?? "KE",
                    FlatEmail = email,
                    FlatTelephone = phone,
                    FlatPostalCode = postcode,
                    SupplierGroupId = group
                };
                map[id] = supplier;
            }
            else
            {
                // Enrich existing entry if alternate contact row has address/city/email
                if (string.IsNullOrWhiteSpace(supplier.FlatCity) && !string.IsNullOrWhiteSpace(place))
                    supplier.FlatCity = place;
                if (string.IsNullOrWhiteSpace(supplier.FlatAddress) && !string.IsNullOrWhiteSpace(street))
                    supplier.FlatAddress = street;
                if (string.IsNullOrWhiteSpace(supplier.FlatEmail) && !string.IsNullOrWhiteSpace(email))
                    supplier.FlatEmail = email;
                if (string.IsNullOrWhiteSpace(supplier.FlatTelephone) && !string.IsNullOrWhiteSpace(phone))
                    supplier.FlatTelephone = phone;
                if (string.IsNullOrWhiteSpace(supplier.FlatPostalCode) && !string.IsNullOrWhiteSpace(postcode))
                    supplier.FlatPostalCode = postcode;
            }
        }

        return map.Values.ToList();
    }

    private static int? FindFieldIndex(List<Unit4InformationBrowserField> fields, params string[] patterns)
    {
        foreach (var field in fields)
        {
            if (string.IsNullOrWhiteSpace(field.PublicPath)) continue;
            foreach (var pattern in patterns)
            {
                if (field.PublicPath.Equals(pattern, StringComparison.OrdinalIgnoreCase) ||
                    field.PublicPath.EndsWith("/" + pattern, StringComparison.OrdinalIgnoreCase) ||
                    field.PublicPath.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                {
                    return field.Index;
                }
            }
        }
        return null;
    }

    private static string? GetStringValue(Dictionary<string, JsonElement> row, int? index)
    {
        if (index == null || !row.TryGetValue(index.Value.ToString(), out var elem))
            return null;

        return elem.ValueKind switch
        {
            JsonValueKind.String => string.IsNullOrWhiteSpace(elem.GetString()) ? null : elem.GetString()!.Trim(),
            JsonValueKind.Number => elem.ToString(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null
        };
    }
}
