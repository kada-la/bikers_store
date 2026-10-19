using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text.Json.Serialization;

namespace SalesManagementSystem.Application.DTOs;

public class SupplierListDto
{
    public string SupplierId { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public string Status { get; set; } = "N";
    public bool IsActive => string.Equals(Status, "N", StringComparison.OrdinalIgnoreCase);
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public string? City { get; set; }
    public string? Country { get; set; }
    public DateTime? LastSyncedAtUtc { get; set; }
}

public class SupplierDetailsDto
{
    public string SupplierId { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public string Status { get; set; } = "N";
    public bool IsActive => string.Equals(Status, "N", StringComparison.OrdinalIgnoreCase);
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? PostalCode { get; set; }
    public string? Country { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public DateTime? LastSyncedAtUtc { get; set; }
    public bool IsLiveFromErp { get; set; }
    public List<SupplierProductDto> Products { get; set; } = new();
}

public class SupplierProductDto
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
    public bool IsActive { get; set; }
}

public class CreateSupplierDto
{
    [Required(ErrorMessage = "Supplier name is required.")]
    [StringLength(200, MinimumLength = 2, ErrorMessage = "Supplier name must be between 2 and 200 characters.")]
    public string SupplierName { get; set; } = string.Empty;

    [StringLength(10, ErrorMessage = "Alias name cannot exceed 10 characters.")]
    public string? AliasName { get; set; }

    [StringLength(100, ErrorMessage = "External reference cannot exceed 100 characters.")]
    public string? ExternalReference { get; set; }

    [StringLength(50, ErrorMessage = "Supplier group ID cannot exceed 50 characters.")]
    public string? SupplierGroupId { get; set; } = "10";

    [EmailAddress(ErrorMessage = "Invalid email address format.")]
    [StringLength(100, ErrorMessage = "Email cannot exceed 100 characters.")]
    public string? Email { get; set; }

    [Phone(ErrorMessage = "Invalid phone number format.")]
    [StringLength(20, ErrorMessage = "Phone number cannot exceed 20 digits.")]
    public string? PhoneNumber { get; set; }

    [StringLength(255, ErrorMessage = "Address cannot exceed 255 characters.")]
    public string? Address { get; set; }

    [StringLength(50, ErrorMessage = "City cannot exceed 50 characters.")]
    public string? City { get; set; }

    [StringLength(20, ErrorMessage = "Postal Code cannot exceed 20 characters.")]
    public string? PostalCode { get; set; }

    [StringLength(50, ErrorMessage = "Country cannot exceed 50 characters.")]
    public string? Country { get; set; } = "Kenya";

    [StringLength(10, ErrorMessage = "Currency cannot exceed 10 characters.")]
    public string? Currency { get; set; } = "KES";

    [StringLength(10, ErrorMessage = "Payment terms cannot exceed 10 characters.")]
    public string? PaymentTerms { get; set; } = "30";
}

public class UpdateSupplierDto
{
    [Required(ErrorMessage = "Supplier name is required.")]
    [StringLength(200, MinimumLength = 2, ErrorMessage = "Supplier name must be between 2 and 200 characters.")]
    public string SupplierName { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "Invalid email address format.")]
    [StringLength(100, ErrorMessage = "Email cannot exceed 100 characters.")]
    public string? Email { get; set; }

    [Phone(ErrorMessage = "Invalid phone number format.")]
    [StringLength(20, ErrorMessage = "Phone number cannot exceed 20 digits.")]
    public string? PhoneNumber { get; set; }

    [StringLength(255, ErrorMessage = "Address cannot exceed 255 characters.")]
    public string? Address { get; set; }

    [StringLength(50, ErrorMessage = "City cannot exceed 50 characters.")]
    public string? City { get; set; }

    [StringLength(20, ErrorMessage = "Postal Code cannot exceed 20 characters.")]
    public string? PostalCode { get; set; }

    [StringLength(50, ErrorMessage = "Country cannot exceed 50 characters.")]
    public string? Country { get; set; }

    public string? Status { get; set; }
}

/// <summary>
/// DTO representing the Unit4 ERP Agresso Supplier payload.
/// Matches Unit4 SupplierDto schema properties.
/// </summary>
public class Unit4SupplierDto
{
    private string? _email;
    private string? _telephone;
    private string? _address;
    private string? _city;
    private string? _postalCode;

    [JsonPropertyName("supplierId")]
    public string? SupplierId { get; set; }

    [JsonPropertyName("supplierName")]
    public string? SupplierName { get; set; }

    [JsonPropertyName("name")]
    public string? Name
    {
        get => SupplierName;
        set => SupplierName ??= value;
    }

    [JsonPropertyName("aliasName")]
    public string? AliasName { get; set; }

    [JsonPropertyName("externalReference")]
    public string? ExternalReference { get; set; }

    [JsonPropertyName("supplierGroupId")]
    public string? SupplierGroupId { get; set; }

    [JsonPropertyName("autoNumbering")]
    public string? AutoNumbering { get; set; }

    [JsonPropertyName("companyId")]
    public string? CompanyId { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("countryCode")]
    public string? CountryCode { get; set; }

    [JsonPropertyName("invoice")]
    public Unit4SupplierInvoiceDto? Invoice { get; set; }

    [JsonPropertyName("contactPoints")]
    public List<Unit4SupplierContactPointDto>? ContactPoints { get; set; }

    [JsonIgnore]
    public string? Email => ContactPoints?.Select(c => c.AdditionalContactInfo?.Email).FirstOrDefault(v => v != null) ?? _email;

    [JsonIgnore]
    public string? Telephone => ContactPoints?.Select(c => c.PhoneNumbers?.Telephone1).FirstOrDefault(v => v != null) ?? _telephone;

    [JsonIgnore]
    public string? Address => ContactPoints?.Select(c => c.Address?.StreetAddress).FirstOrDefault(v => v != null) ?? _address;

    [JsonIgnore]
    public string? City => ContactPoints?.Select(c => c.Address?.Place).FirstOrDefault(v => v != null) ?? _city;

    [JsonIgnore]
    public string? PostalCode => ContactPoints?.Select(c => c.Address?.Postcode).FirstOrDefault(v => v != null) ?? _postalCode;

    [JsonPropertyName("email")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FlatEmail { get => _email; set => _email = value; }

    [JsonPropertyName("telephone")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FlatTelephone { get => _telephone; set => _telephone = value; }

    [JsonPropertyName("address")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FlatAddress { get => _address; set => _address = value; }

    [JsonPropertyName("city")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FlatCity { get => _city; set => _city = value; }

    [JsonPropertyName("postalCode")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FlatPostalCode { get => _postalCode; set => _postalCode = value; }
}

public sealed class Unit4SupplierInvoiceDto
{
    [JsonPropertyName("currencyCode")]
    public string? CurrencyCode { get; set; }

    [JsonPropertyName("paymentTermsId")]
    public string? PaymentTermsId { get; set; }
}

public sealed class Unit4SupplierContactPointDto
{
    [JsonPropertyName("address")]
    public Unit4SupplierAddressDto? Address { get; set; }

    [JsonPropertyName("additionalContactInfo")]
    public Unit4SupplierAdditionalContactInfoDto? AdditionalContactInfo { get; set; }

    [JsonPropertyName("phoneNumbers")]
    public Unit4SupplierPhoneNumbersDto? PhoneNumbers { get; set; }
}

public sealed class Unit4SupplierAddressDto
{
    [JsonPropertyName("countryCode")]
    public string? CountryCode { get; set; }

    [JsonPropertyName("place")]
    public string? Place { get; set; }

    [JsonPropertyName("postcode")]
    public string? Postcode { get; set; }

    [JsonPropertyName("streetAddress")]
    public string? StreetAddress { get; set; }
}

public sealed class Unit4SupplierAdditionalContactInfoDto
{
    [JsonPropertyName("eMail")]
    public string? Email { get; set; }
}

public sealed class Unit4SupplierPhoneNumbersDto
{
    [JsonPropertyName("telephone1")]
    public string? Telephone1 { get; set; }
}

public record SupplierLookupDto(string SupplierId, string SupplierName, string? City, bool IsActive);
