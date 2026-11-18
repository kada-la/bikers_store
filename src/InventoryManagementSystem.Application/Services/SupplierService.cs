using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using InventoryManagementSystem.Application.Common;
using InventoryManagementSystem.Application.DTOs;
using InventoryManagementSystem.Application.Interfaces;
using InventoryManagementSystem.Domain.Common;
using InventoryManagementSystem.Domain.Entities;

namespace InventoryManagementSystem.Application.Services;

public class SupplierService : ISupplierService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUnit4SupplierClient _unit4Client;
    private readonly Unit4Settings _settings;

    public SupplierService(
        IUnitOfWork unitOfWork,
        IUnit4SupplierClient unit4Client,
        Unit4Settings settings)
    {
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _unit4Client = unit4Client ?? throw new ArgumentNullException(nameof(unit4Client));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    public async Task<Result<IReadOnlyList<SupplierListDto>>> GetAllAsync(bool liveErp = false, int offset = 0, int limit = 50, CancellationToken cancellationToken = default)
    {
        if (liveErp)
        {
            var erpResult = await _unit4Client.SearchSuppliersAsync(offset: offset, limit: limit, cancellationToken: cancellationToken);
            if (erpResult.IsFailure)
            {
                return Result<IReadOnlyList<SupplierListDto>>.Failure(erpResult.ErrorMessage!, erpResult.ErrorCode);
            }

            var existing = await _unitOfWork.Suppliers.GetAllAsync();
            var existingMap = new Dictionary<string, Supplier>(StringComparer.OrdinalIgnoreCase);
            foreach (var sup in existing)
            {
                existingMap[sup.SupplierId] = sup;
            }

            var now = DateTime.UtcNow;
            var persistedAny = false;

            foreach (var erpSupplier in erpResult.Value
                .Where(s => !string.IsNullOrWhiteSpace(s.SupplierId))
                .GroupBy(s => s.SupplierId!.Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First()))
            {
                var id = Truncate(erpSupplier.SupplierId!.Trim(), 50);
                var rawName = erpSupplier.Name ?? erpSupplier.SupplierName;
                var name = Truncate(string.IsNullOrWhiteSpace(rawName) ? id : rawName.Trim(), 200);
                var status = string.IsNullOrWhiteSpace(erpSupplier.Status) ? "N" : erpSupplier.Status.Trim()[..1];

                if (existingMap.TryGetValue(id, out var local))
                {
                    local.SupplierName = name;
                    local.Status = status;
                    local.Email = TruncateOrNull(erpSupplier.Email, 100) ?? local.Email;
                    local.PhoneNumber = TruncateOrNull(erpSupplier.Telephone, 20) ?? local.PhoneNumber;
                    local.Address = TruncateOrNull(erpSupplier.Address, 255) ?? local.Address;
                    local.City = TruncateOrNull(erpSupplier.City, 50) ?? local.City;
                    local.PostalCode = TruncateOrNull(erpSupplier.PostalCode, 20) ?? local.PostalCode;
                    local.Country = TruncateOrNull(erpSupplier.CountryCode, 50) ?? local.Country;
                    local.UpdatedAtUtc = now;
                    local.LastSyncedAtUtc = now;

                    _unitOfWork.Suppliers.Update(local);
                }
                else
                {
                    var created = new Supplier
                    {
                        SupplierId = id,
                        SupplierName = name,
                        Status = status,
                        Email = TruncateOrNull(erpSupplier.Email, 100),
                        PhoneNumber = TruncateOrNull(erpSupplier.Telephone, 20),
                        Address = TruncateOrNull(erpSupplier.Address, 255),
                        City = TruncateOrNull(erpSupplier.City, 50),
                        PostalCode = TruncateOrNull(erpSupplier.PostalCode, 20),
                        Country = TruncateOrNull(erpSupplier.CountryCode, 50),
                        CreatedAtUtc = now,
                        UpdatedAtUtc = now,
                        LastSyncedAtUtc = now
                    };
                    existingMap[id] = created;
                    await _unitOfWork.Suppliers.AddAsync(created);
                }

                persistedAny = true;
            }

            if (persistedAny)
            {
                await _unitOfWork.CompleteAsync(cancellationToken);
            }

            var liveSuppliers = erpResult.Value.Select(MapSupplierListDto)
                .OrderBy(s => s.SupplierName)
                .ToList();
            return Result.Success<IReadOnlyList<SupplierListDto>>(liveSuppliers);
        }

        var localSuppliers = await _unitOfWork.Suppliers.GetAllAsync();
        var suppliers = localSuppliers.Select(MapSupplierListDto)
            .OrderBy(s => s.SupplierName)
            .ToList();
        return Result.Success<IReadOnlyList<SupplierListDto>>(suppliers);
    }

    public async Task<IReadOnlyList<SupplierListDto>> SearchAsync(string searchTerm, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(searchTerm))
        {
            var allSuppliers = await GetAllAsync(false, cancellationToken: cancellationToken);
            return allSuppliers.Value;
        }

        var suppliers = await _unitOfWork.Suppliers.SearchSuppliersAsync(searchTerm.Trim());
        return suppliers.Select(s => new SupplierListDto
        {
            SupplierId = s.SupplierId,
            SupplierName = s.SupplierName,
            Status = s.Status,
            Email = s.Email,
            PhoneNumber = s.PhoneNumber,
            City = s.City,
            Country = s.Country,
            LastSyncedAtUtc = s.LastSyncedAtUtc
        }).OrderBy(s => s.SupplierName).ToList();
    }

    public async Task<Result<SupplierDetailsDto?>> GetByIdAsync(string supplierId, bool fromErp = false, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(supplierId))
            return Result.Success<SupplierDetailsDto?>(null);

        var local = await _unitOfWork.Suppliers.GetByIdAsync(supplierId);
        if (local != null && !fromErp)
        {
            return Result.Success<SupplierDetailsDto?>(MapSupplierDetailsDto(local, false));
        }

        var erpResult = await _unit4Client.GetSupplierAsync(supplierId, cancellationToken: cancellationToken);
        if (erpResult.IsFailure)
        {
            return Result<SupplierDetailsDto?>.Failure(erpResult.ErrorMessage!, erpResult.ErrorCode);
        }

        var erpSupplier = erpResult.Value;
        var supplierName = erpSupplier.Name ?? erpSupplier.SupplierName;
        if (string.IsNullOrWhiteSpace(supplierName))
        {
            return Result.Failure<SupplierDetailsDto?>("Unit4 ERP returned a supplier without a name.");
        }

        var returnedId = Truncate(
            (string.IsNullOrWhiteSpace(erpSupplier.SupplierId) ? supplierId : erpSupplier.SupplierId).Trim(),
            50);
        var now = DateTime.UtcNow;
        local ??= await _unitOfWork.Suppliers.GetByIdAsync(returnedId);

        if (local == null)
        {
            local = new Supplier
            {
                SupplierId = returnedId,
                CreatedAtUtc = now
            };
            await _unitOfWork.Suppliers.AddAsync(local);
        }

        local.SupplierName = Truncate(supplierName.Trim(), 200);
        local.Status = string.IsNullOrWhiteSpace(erpSupplier.Status) ? local.Status : erpSupplier.Status.Trim()[..1];
        local.Email = TruncateOrNull(erpSupplier.Email, 100);
        local.PhoneNumber = TruncateOrNull(erpSupplier.Telephone, 20);
        local.Address = TruncateOrNull(erpSupplier.Address, 255);
        local.City = TruncateOrNull(erpSupplier.City, 50);
        local.PostalCode = TruncateOrNull(erpSupplier.PostalCode, 20);
        local.Country = TruncateOrNull(erpSupplier.CountryCode, 50);
        local.UpdatedAtUtc = now;
        local.LastSyncedAtUtc = now;

        await _unitOfWork.CompleteAsync(cancellationToken);

        return Result.Success<SupplierDetailsDto?>(MapSupplierDetailsDto(local, true));
    }

    public async Task<Result<SupplierDetailsDto>> CreateAsync(CreateSupplierDto dto, CancellationToken cancellationToken = default)
    {
        if (dto == null)
            return Result.Failure<SupplierDetailsDto>("Invalid supplier data.");

        var supplierName = dto.SupplierName.Trim();
        var aliasName = string.IsNullOrWhiteSpace(dto.AliasName)
            ? supplierName[..Math.Min(supplierName.Length, 10)]
            : dto.AliasName.Trim();

        var supplierGroup = !string.IsNullOrWhiteSpace(dto.SupplierGroupId) ? dto.SupplierGroupId.Trim() : "CM";
        var paymentMethod = !string.IsNullOrWhiteSpace(dto.PaymentMethod) ? dto.PaymentMethod.Trim() : "IE";
        var currency = !string.IsNullOrWhiteSpace(dto.Currency) ? dto.Currency.Trim() : "USD";
        var paymentTerms = !string.IsNullOrWhiteSpace(dto.PaymentTerms) ? dto.PaymentTerms.Trim() : "30";

        var relatedValues = new List<Unit4SupplierRelatedValueDto>
        {
            new()
            {
                RelationId = "AV",
                RelationName = "SUPPGRP",
                RelatedValue = supplierGroup,
                Percentage = 100.0m,
                DateFrom = "1900-01-01T00:00:00.000",
                DateTo = "2099-12-31T00:00:00.000"
            }
        };

        if (!string.IsNullOrWhiteSpace(_settings.DefaultEntityRelationValue))
        {
            relatedValues.Add(new Unit4SupplierRelatedValueDto
            {
                RelationId = "23",
                RelationName = "ENTITY",
                RelatedValue = _settings.DefaultEntityRelationValue.Trim(),
                Percentage = 100.0m,
                DateFrom = "1900-01-01T00:00:00.000",
                DateTo = "2099-12-31T00:00:00.000"
            });
        }

        if (!string.IsNullOrWhiteSpace(_settings.DefaultInstitutionRelationValue))
        {
            relatedValues.Add(new Unit4SupplierRelatedValueDto
            {
                RelationId = "WP43",
                RelationName = "INSTITUTION",
                RelatedValue = _settings.DefaultInstitutionRelationValue.Trim(),
                Percentage = 100.0m,
                DateFrom = "1900-01-01T00:00:00.000",
                DateTo = "2099-12-31T00:00:00.000"
            });
        }

        // 1. Build Unit4 DTO payload
        var unit4Payload = new Unit4SupplierDto
        {
            SupplierName = supplierName,
            AliasName = aliasName,
            ExternalReference = string.IsNullOrWhiteSpace(dto.ExternalReference)
                ? $"BIKERS-{Guid.NewGuid():N}"
                : dto.ExternalReference.Trim(),
            SupplierGroupId = supplierGroup,
            Status = "N",
            CountryCode = "KE",
            ContactPoints = BuildContactPoints(dto),
            Invoice = new Unit4SupplierInvoiceDto
            {
                CurrencyCode = currency,
                PaymentTermsId = paymentTerms,
                PaymentMethod = paymentMethod
            },
            RelatedValues = relatedValues
        };

        // 2. Post to Unit4 ERP
        var erpResult = await _unit4Client.CreateSupplierAsync(unit4Payload, cancellationToken);
        if (erpResult.IsFailure)
        {
            return Result<SupplierDetailsDto>.Failure(erpResult.ErrorMessage!, erpResult.ErrorCode);
        }

        var createdSupplier = erpResult.Value;
        if (string.IsNullOrWhiteSpace(createdSupplier.SupplierId))
        {
            return Result.Failure<SupplierDetailsDto>("Unit4 ERP created the supplier but did not return its supplier ID.");
        }

        var id = createdSupplier.SupplierId.Trim();
        if (await _unitOfWork.Suppliers.ExistsAsync(id))
        {
            return Result.Failure<SupplierDetailsDto>($"Unit4 ERP returned supplier ID '{id}', which already exists locally.");
        }

        var now = DateTime.UtcNow;
        var localSupplier = new Supplier
        {
            SupplierId = id,
            SupplierName = createdSupplier.Name ?? createdSupplier.SupplierName ?? dto.SupplierName.Trim(),
            Status = createdSupplier.Status ?? "N",
            Email = createdSupplier.Email ?? dto.Email?.Trim(),
            PhoneNumber = createdSupplier.Telephone ?? dto.PhoneNumber?.Trim(),
            Address = createdSupplier.Address ?? dto.Address?.Trim(),
            City = createdSupplier.City ?? dto.City?.Trim(),
            PostalCode = createdSupplier.PostalCode ?? dto.PostalCode?.Trim(),
            Country = createdSupplier.CountryCode ?? dto.Country?.Trim(),
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            LastSyncedAtUtc = now
        };

        await _unitOfWork.Suppliers.AddAsync(localSupplier);
        await _unitOfWork.CompleteAsync(cancellationToken);

        var details = new SupplierDetailsDto
        {
            SupplierId = localSupplier.SupplierId,
            SupplierName = localSupplier.SupplierName,
            Status = localSupplier.Status,
            Email = localSupplier.Email,
            PhoneNumber = localSupplier.PhoneNumber,
            Address = localSupplier.Address,
            City = localSupplier.City,
            PostalCode = localSupplier.PostalCode,
            Country = localSupplier.Country,
            CreatedAtUtc = localSupplier.CreatedAtUtc,
            UpdatedAtUtc = localSupplier.UpdatedAtUtc,
            LastSyncedAtUtc = localSupplier.LastSyncedAtUtc,
            IsLiveFromErp = true
        };

        return Result.Success(details);
    }

    public async Task<Result> UpdateAsync(string supplierId, UpdateSupplierDto dto, CancellationToken cancellationToken = default)
    {
        if (dto == null) return Result.Failure("Invalid supplier data.");

        var local = await _unitOfWork.Suppliers.GetByIdAsync(supplierId);
        if (local == null) return Result.Failure($"Supplier '{supplierId}' not found.");

        local.SupplierName = dto.SupplierName.Trim();
        local.Email = dto.Email?.Trim();
        local.PhoneNumber = dto.PhoneNumber?.Trim();
        local.Address = dto.Address?.Trim();
        local.City = dto.City?.Trim();
        local.PostalCode = dto.PostalCode?.Trim();
        local.Country = dto.Country?.Trim();
        if (!string.IsNullOrWhiteSpace(dto.Status))
            local.Status = dto.Status.Trim().ToUpperInvariant();
        local.UpdatedAtUtc = DateTime.UtcNow;

        _unitOfWork.Suppliers.Update(local);
        await _unitOfWork.CompleteAsync(cancellationToken);

        return Result.Success();
    }

    public async Task<Result> CloseAsync(string supplierId, CancellationToken cancellationToken = default)
    {
        var local = await _unitOfWork.Suppliers.GetByIdAsync(supplierId);
        if (local == null) return Result.Failure($"Supplier '{supplierId}' not found.");

        // 1. Notify Unit4 ERP to close the supplier (sets status to 'C')
        var erpResult = await _unit4Client.CloseSupplierAsync(supplierId, null, cancellationToken);

        // 2. Set local status to 'C' (Closed)
        local.Status = "C";
        local.UpdatedAtUtc = DateTime.UtcNow;
        if (erpResult.IsSuccess)
            local.LastSyncedAtUtc = DateTime.UtcNow;

        _unitOfWork.Suppliers.Update(local);
        await _unitOfWork.CompleteAsync(cancellationToken);

        return Result.Success();
    }

    public async Task<Result<IReadOnlyList<CodeDescriptionOption>>> GetSupplierGroupsAsync(CancellationToken cancellationToken = default)
    {
        return await _unit4Client.GetSupplierGroupsAsync(cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<SupplierLookupDto>> GetLookupAsync(CancellationToken cancellationToken = default)
    {
        var suppliers = await _unitOfWork.Suppliers.GetAllAsync();
        return suppliers
            .Where(s => s.IsActive)
            .OrderBy(s => s.SupplierName)
            .Select(s => new SupplierLookupDto(s.SupplierId, s.SupplierName, s.City, s.IsActive))
            .ToList();
    }

    public async Task<Result> AssignProductAsync(string supplierId, string productId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(productId))
            return Result.Failure("Product ID is required.");

        var supplier = await _unitOfWork.Suppliers.GetByIdAsync(supplierId);
        if (supplier == null)
            return Result.Failure($"Supplier '{supplierId}' not found.");

        var product = await _unitOfWork.Products.GetByIdAsync(productId.Trim());
        if (product == null)
            return Result.Failure($"Product '{productId}' not found.");

        product.SupplierId = supplierId;
        _unitOfWork.Products.Update(product);
        await _unitOfWork.CompleteAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result> UnassignProductAsync(string supplierId, string productId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(productId))
            return Result.Failure("Product ID is required.");

        var product = await _unitOfWork.Products.GetByIdAsync(productId.Trim());
        if (product == null)
            return Result.Failure($"Product '{productId}' not found.");

        if (product.SupplierId == supplierId)
        {
            product.SupplierId = null;
            _unitOfWork.Products.Update(product);
            await _unitOfWork.CompleteAsync(cancellationToken);
        }

        return Result.Success();
    }

    private static SupplierListDto MapSupplierListDto(Unit4SupplierDto supplier) => new()
    {
        SupplierId = supplier.SupplierId ?? string.Empty,
        SupplierName = supplier.Name ?? string.Empty,
        Status = supplier.Status ?? "N",
        Email = supplier.Email,
        PhoneNumber = supplier.Telephone,
        City = supplier.City,
        Country = supplier.CountryCode,
        LastSyncedAtUtc = DateTime.UtcNow
    };

    private static SupplierListDto MapSupplierListDto(Supplier supplier) => new()
    {
        SupplierId = supplier.SupplierId,
        SupplierName = supplier.SupplierName,
        Status = supplier.Status,
        Email = supplier.Email,
        PhoneNumber = supplier.PhoneNumber,
        City = supplier.City,
        Country = supplier.Country,
        LastSyncedAtUtc = supplier.LastSyncedAtUtc
    };

    private static SupplierDetailsDto MapSupplierDetailsDto(Supplier supplier, bool isLiveFromErp) => new()
    {
        SupplierId = supplier.SupplierId,
        SupplierName = supplier.SupplierName,
        Status = supplier.Status,
        Email = supplier.Email,
        PhoneNumber = supplier.PhoneNumber,
        Address = supplier.Address,
        City = supplier.City,
        PostalCode = supplier.PostalCode,
        Country = supplier.Country,
        CreatedAtUtc = supplier.CreatedAtUtc,
        UpdatedAtUtc = supplier.UpdatedAtUtc,
        LastSyncedAtUtc = supplier.LastSyncedAtUtc,
        IsLiveFromErp = isLiveFromErp,
        Products = supplier.Products?
            .Select(p => new SupplierProductDto
            {
                ProductId = p.ProductId,
                ProductName = p.ProductName,
                CategoryId = p.CategoryId,
                CategoryName = p.Category?.CategoryName ?? string.Empty,
                Price = p.Price,
                StockQuantity = p.StockQuantity,
                IsActive = p.IsActive
            })
            .OrderBy(p => p.ProductName)
            .ToList() ?? new List<SupplierProductDto>()
    };

    private static List<Unit4SupplierContactPointDto>? BuildContactPoints(CreateSupplierDto dto)
    {
        var street = !string.IsNullOrWhiteSpace(dto.Address) ? dto.Address.Trim() : "Enterprise Road";
        var city = !string.IsNullOrWhiteSpace(dto.City) ? dto.City.Trim() : "Nairobi";
        var postcode = !string.IsNullOrWhiteSpace(dto.PostalCode) ? dto.PostalCode.Trim() : "00100";
        var country = !string.IsNullOrWhiteSpace(dto.Country)
            ? (dto.Country.Trim().Length == 2 ? dto.Country.Trim().ToUpperInvariant() : "KE")
            : "KE";

        return new List<Unit4SupplierContactPointDto>
        {
            new()
            {
                ContactPointType = "1",
                SortOrder = 0,
                Address = new Unit4SupplierAddressDto
                {
                    CountryCode = country,
                    Place = city,
                    Postcode = postcode,
                    StreetAddress = street
                },
                AdditionalContactInfo = !string.IsNullOrWhiteSpace(dto.Email)
                    ? new Unit4SupplierAdditionalContactInfoDto
                    {
                        Email = dto.Email.Trim()
                    }
                    : null,
                PhoneNumbers = !string.IsNullOrWhiteSpace(dto.PhoneNumber)
                    ? new Unit4SupplierPhoneNumbersDto
                    {
                        Telephone1 = dto.PhoneNumber.Trim()
                    }
                    : null
            }
        };
    }

    private static string Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength];

    private static string? TruncateOrNull(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
