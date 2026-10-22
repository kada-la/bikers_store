namespace SalesManagementSystem.Application.Common;

public class Unit4Settings
{
    public const string SectionName = "Unit4";

    public string BaseUrl { get; set; } = "https://ubw-preview.unit4cloud.com/uk_pgr_prev_webapi/";
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string Client { get; set; } = string.Empty;
    public string CompanyId { get; set; } = string.Empty;
    public string SupplierReportId { get; set; } = "2103";
}
