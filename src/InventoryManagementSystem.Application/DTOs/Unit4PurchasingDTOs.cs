using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace InventoryManagementSystem.Application.DTOs;

/// <summary>
/// Unit4 Business World Purchase Order DTO matching:
/// - GET/POST/PATCH /v1/purchase-orders (Agresso.PaS.PurchaseOrder.PublicApi.Web.Http.PurchaseOrderDto)
/// - GET /v1/objects/purchase-orders (Unit4.BusinessWorld.PublicApi.Objects.PurchaseOrder)
/// </summary>
public sealed class Unit4PurchaseOrderDto
{
    [JsonPropertyName("companyId")]
    public string? CompanyId { get; set; }

    [JsonPropertyName("orderNumber")]
    public long OrderNumber { get; set; }

    [JsonPropertyName("orderDate")]
    public string? OrderDate { get; set; }

    [JsonPropertyName("orderStatus")]
    public string OrderStatus { get; set; } = "O";

    [JsonPropertyName("orderType")]
    public string OrderType { get; set; } = "10";

    [JsonPropertyName("currencyCode")]
    public string? CurrencyCode { get; set; } = "KES";

    [JsonPropertyName("orderExchangeRate")]
    public decimal? OrderExchangeRate { get; set; }

    [JsonPropertyName("exchangeRate")]
    public decimal? ExchangeRate { get; set; }

    [JsonPropertyName("paymentTermsId")]
    public string? PaymentTermsId { get; set; }

    [JsonPropertyName("paymentTermsDescription")]
    public string? PaymentTermsDescription { get; set; }

    [JsonPropertyName("paymentMethod")]
    public string? PaymentMethod { get; set; }

    [JsonPropertyName("requestedBy")]
    public string? RequestedBy { get; set; }

    [JsonPropertyName("responsible")]
    public string? Responsible { get; set; }

    [JsonPropertyName("supplierId")]
    public string? SupplierId { get; set; }

    [JsonPropertyName("externalReference")]
    public string? ExternalReference { get; set; }

    [JsonPropertyName("headerText")]
    public string? HeaderText { get; set; }

    [JsonPropertyName("ledgerType")]
    public string? LedgerType { get; set; } = "P";

    [JsonPropertyName("transactionType")]
    public string? TransactionType { get; set; } = "PO";

    [JsonPropertyName("treatmentCode")]
    public string? TreatmentCode { get; set; } = "10";

    [JsonPropertyName("invoiceControl")]
    public int? InvoiceControl { get; set; } = 4;

    [JsonPropertyName("updatedAt")]
    public string? UpdatedAt { get; set; }

    [JsonPropertyName("updatedBy")]
    public string? UpdatedBy { get; set; }

    [JsonPropertyName("orderBuyerInformation")]
    public Unit4OrderBuyerDto? OrderBuyerInformation { get; set; }

    [JsonPropertyName("orderSellerInformation")]
    public Unit4OrderSellerDto? OrderSellerInformation { get; set; }

    [JsonPropertyName("orderDeliveryInformation")]
    public Unit4OrderDeliveryDto? OrderDeliveryInformation { get; set; }

    [JsonPropertyName("orderLineInformation")]
    public List<Unit4OrderLineDto>? OrderLineInformation { get; set; }

    public string? ResolveSupplierId()
        => !string.IsNullOrWhiteSpace(SupplierId)
            ? SupplierId.Trim()
            : OrderSellerInformation?.SellerId?.Trim();

    public decimal ResolveExchangeRate()
        => OrderExchangeRate is > 0 ? OrderExchangeRate.Value : (ExchangeRate is > 0 ? ExchangeRate.Value : 1m);
}

public sealed class Unit4OrderBuyerDto
{
    [JsonPropertyName("buyerCompanyID")]
    public string? BuyerCompanyId { get; set; }
}

public sealed class Unit4OrderSellerDto
{
    [JsonPropertyName("sellerId")]
    public string? SellerId { get; set; }
}

public sealed class Unit4OrderDeliveryDto
{
    [JsonPropertyName("deliveryAddressId")]
    public int? DeliveryAddressId { get; set; }

    [JsonPropertyName("deliveryAddress")]
    public string? DeliveryAddress { get; set; }

    [JsonPropertyName("manualDeliveryAddress")]
    public string? ManualDeliveryAddress { get; set; }

    [JsonPropertyName("deliveryDate")]
    public string? DeliveryDate { get; set; }

    [JsonPropertyName("deliveryDateType")]
    public string? DeliveryDateType { get; set; }

    [JsonPropertyName("deliveryDateTypeContent")]
    public string? DeliveryDateTypeContent { get; set; } = "D";

    [JsonPropertyName("deliveryMethod")]
    public string? DeliveryMethod { get; set; } = "N/A";

    [JsonPropertyName("deliveryTerms")]
    public string? DeliveryTerms { get; set; } = "FOB";

    [JsonPropertyName("deliveryComment")]
    public string? DeliveryComment { get; set; }

    [JsonPropertyName("deliveryDescription")]
    public string? DeliveryDescription { get; set; }
}

public sealed class Unit4LineDimensionDto
{
    [JsonPropertyName("attributeId")]
    public string? AttributeId { get; set; }

    [JsonPropertyName("dimValue")]
    public string? DimValue { get; set; }
}

public sealed class Unit4OrderLineDto
{
    [JsonPropertyName("lineNumber")]
    public int LineNumber { get; set; }

    [JsonPropertyName("productId")]
    public string? ProductId { get; set; }

    [JsonPropertyName("productDescription")]
    public string? ProductDescription { get; set; }

    [JsonPropertyName("productGroup")]
    public string? ProductGroup { get; set; }

    [JsonPropertyName("productText")]
    public string? ProductText { get; set; }

    [JsonPropertyName("supplierId")]
    public string? SupplierId { get; set; }

    [JsonPropertyName("sellerProduct")]
    public string? SellerProduct { get; set; }

    [JsonPropertyName("sellerProductDescription")]
    public string? SellerProductDescription { get; set; }

    [JsonPropertyName("warehouse")]
    public string? Warehouse { get; set; }

    [JsonPropertyName("unit")]
    public string? Unit { get; set; } = "UN";

    [JsonPropertyName("unitDescription")]
    public string? UnitDescription { get; set; }

    [JsonPropertyName("quantity")]
    public decimal Quantity { get; set; }

    [JsonPropertyName("deliveredNumber")]
    public decimal? DeliveredNumber { get; set; }

    [JsonPropertyName("unitPrice")]
    public decimal UnitPrice { get; set; }

    [JsonPropertyName("amount")]
    public decimal? Amount { get; set; }

    [JsonPropertyName("currencyAmount")]
    public decimal CurrencyAmount { get; set; }

    [JsonPropertyName("currencyCode")]
    public string? CurrencyCode { get; set; }

    [JsonPropertyName("lineDeliveryDate")]
    public string? LineDeliveryDate { get; set; }

    [JsonPropertyName("deliveryDate")]
    public string? DeliveryDate { get; set; }

    [JsonPropertyName("lineStatus")]
    public string LineStatus { get; set; } = "O";

    [JsonPropertyName("account")]
    public string? Account { get; set; }

    [JsonPropertyName("taxCode")]
    public string? TaxCode { get; set; }

    [JsonPropertyName("taxSystem")]
    public string? TaxSystem { get; set; }

    [JsonPropertyName("requisition")]
    public long? Requisition { get; set; }

    [JsonPropertyName("percentageSplit")]
    public decimal? PercentageSplit { get; set; }

    [JsonPropertyName("attId1")]
    public string? AttId1 { get; set; }

    [JsonPropertyName("attId2")]
    public string? AttId2 { get; set; }

    [JsonPropertyName("attId3")]
    public string? AttId3 { get; set; }

    [JsonPropertyName("attId4")]
    public string? AttId4 { get; set; }

    [JsonPropertyName("attId5")]
    public string? AttId5 { get; set; }

    [JsonPropertyName("attId6")]
    public string? AttId6 { get; set; }

    [JsonPropertyName("attId7")]
    public string? AttId7 { get; set; }

    [JsonPropertyName("lineDimension1")]
    public Unit4LineDimensionDto? LineDimension1 { get; set; }

    [JsonPropertyName("lineDimension2")]
    public Unit4LineDimensionDto? LineDimension2 { get; set; }

    [JsonPropertyName("lineDimension5")]
    public Unit4LineDimensionDto? LineDimension5 { get; set; }

    [JsonPropertyName("lineDimension7")]
    public Unit4LineDimensionDto? LineDimension7 { get; set; }
}

/// <summary>
/// Compact PO line projection returned by GET /v1/query/purchase-orders.
/// </summary>
public sealed class Unit4PurchaseOrderQueryDto
{
    [JsonPropertyName("orderNumber")]
    public long OrderNumber { get; set; }

    [JsonPropertyName("lineNumber")]
    public int LineNumber { get; set; }

    [JsonPropertyName("productId")]
    public string? ProductId { get; set; }

    [JsonPropertyName("productDescription")]
    public string? ProductDescription { get; set; }

    [JsonPropertyName("quantity")]
    public decimal Quantity { get; set; }

    [JsonPropertyName("deliveredNumber")]
    public decimal DeliveredNumber { get; set; }

    [JsonPropertyName("currencyAmount")]
    public decimal CurrencyAmount { get; set; }

    [JsonPropertyName("currencyCode")]
    public string? CurrencyCode { get; set; }

    [JsonPropertyName("lineStatus")]
    public string? LineStatus { get; set; }

    [JsonPropertyName("lineDeliveryDate")]
    public string? LineDeliveryDate { get; set; }

    [JsonPropertyName("requestedBy")]
    public string? RequestedBy { get; set; }

    [JsonPropertyName("responsible")]
    public string? Responsible { get; set; }

    [JsonPropertyName("unit")]
    public string? Unit { get; set; }
}

/// <summary>
/// Returned by bounded GET /v1/objects/requisitions queries.
/// </summary>
public sealed class Unit4RequisitionObjectDto
{
    [JsonPropertyName("companyId")]
    public string? CompanyId { get; set; }

    [JsonPropertyName("orderNumber")]
    public long OrderNumber { get; set; }

    [JsonPropertyName("requestedBy")]
    public string? RequestedBy { get; set; }

    [JsonPropertyName("requisitionerId")]
    public string? RequisitionerId { get; set; }

    [JsonPropertyName("requisitionName")]
    public string? RequisitionName { get; set; }

    [JsonPropertyName("requisitionLineInformation")]
    public List<Unit4RequisitionLineObjectDto>? RequisitionLineInformation { get; set; }
}

public sealed class Unit4RequisitionLineObjectDto
{
    [JsonPropertyName("orderLineNumber")]
    public int OrderLineNumber { get; set; }

    [JsonPropertyName("productId")]
    public string? ProductId { get; set; }

    [JsonPropertyName("productDescription")]
    public string? ProductDescription { get; set; }

    [JsonPropertyName("productText")]
    public string? ProductText { get; set; }

    [JsonPropertyName("quantity")]
    public decimal Quantity { get; set; }

    [JsonPropertyName("unit")]
    public string? Unit { get; set; }

    [JsonPropertyName("unitPrice")]
    public decimal UnitPrice { get; set; }

    [JsonPropertyName("currencyCode")]
    public string? CurrencyCode { get; set; }

    [JsonPropertyName("currencyAmount")]
    public decimal CurrencyAmount { get; set; }

    [JsonPropertyName("amount")]
    public decimal Amount { get; set; }

    [JsonPropertyName("supplierId")]
    public string? SupplierId { get; set; }

    [JsonPropertyName("warehouse")]
    public string? Warehouse { get; set; }

    [JsonPropertyName("purchaseOrder")]
    public long? PurchaseOrder { get; set; }

    [JsonPropertyName("lineStatus")]
    public string? LineStatus { get; set; }

    [JsonPropertyName("workflowState")]
    public string? WorkflowState { get; set; }

    [JsonPropertyName("account")]
    public string? Account { get; set; }

    [JsonPropertyName("deliveryDate")]
    public string? DeliveryDate { get; set; }

    [JsonPropertyName("externalReference")]
    public string? ExternalReference { get; set; }
}

/// <summary>
/// Payload for POST /v1/me/purchasing/requisitions (RequisitionDto).
/// </summary>
public sealed class Unit4RequisitionCreateDto
{
    [JsonPropertyName("companyId")]
    public string? CompanyId { get; set; }

    [JsonPropertyName("requisitionName")]
    public string RequisitionName { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("requestedBy")]
    public string? RequestedBy { get; set; }

    [JsonPropertyName("requisitionerId")]
    public string? RequisitionerId { get; set; }

    [JsonPropertyName("externalReference")]
    public string? ExternalReference { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("orderNumber")]
    public long? OrderNumber { get; set; }

    [JsonPropertyName("details")]
    public List<Unit4RequisitionDetailCreateDto> Details { get; set; } = new();
}

public sealed class Unit4RequisitionDetailCreateDto
{
    [JsonPropertyName("product")]
    public string Product { get; set; } = string.Empty;

    [JsonPropertyName("productDescription")]
    public string? ProductDescription { get; set; }

    [JsonPropertyName("quantity")]
    public decimal Quantity { get; set; }

    [JsonPropertyName("unit")]
    public string Unit { get; set; } = "UN";

    [JsonPropertyName("unitPrice")]
    public decimal UnitPrice { get; set; }

    [JsonPropertyName("currencyCode")]
    public string CurrencyCode { get; set; } = "KES";

    [JsonPropertyName("currencyAmount")]
    public decimal CurrencyAmount { get; set; }

    [JsonPropertyName("supplierId")]
    public string? SupplierId { get; set; }

    [JsonPropertyName("warehouse")]
    public string? Warehouse { get; set; } = "STORE1";

    [JsonPropertyName("comment")]
    public string? Comment { get; set; }
}
