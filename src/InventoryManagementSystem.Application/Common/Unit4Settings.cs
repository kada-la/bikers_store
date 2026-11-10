namespace InventoryManagementSystem.Application.Common;

public class Unit4Settings
{
    public const string SectionName = "Unit4";

    public string BaseUrl { get; set; } = string.Empty;
    public string CompanyId { get; set; } = string.Empty;
    public string Client
    {
        get => !string.IsNullOrWhiteSpace(_client) ? _client : CompanyId;
        set => _client = value;
    }
    private string _client = string.Empty;
    public string SupplierReportId { get; set; } = string.Empty;
    public string DefaultEntityRelationValue { get; set; } = string.Empty;
    public string DefaultInstitutionRelationValue { get; set; } = string.Empty;
}
