using System.Collections.Generic;

namespace InventoryManagementSystem.Application.Common;

public record CodeDescriptionOption(string Code, string Description, string DisplayText);

public static class SupplierReferenceData
{
    public static readonly IReadOnlyList<CodeDescriptionOption> SupplierGroups = new List<CodeDescriptionOption>
    {
        new("CM", "Commercial Supplier", "CM - Commercial Supplier"),
        new("A2", "Associates AP (Consultants)", "A2 - Associates AP (Consultants)"),
        new("CG2", "ICRAF HOSTED INSTITUTIONS CG", "CG2 - ICRAF HOSTED INSTITUTIONS CG"),
        new("CP", "CGIAR Hosted institutions Accounts Payable", "CP - CGIAR Hosted institutions Accounts Payable"),
        new("CS", "Contractor Staff", "CS - Contractor Staff"),
        new("EM", "Employees", "EM - Employees"),
        new("HO2", "ICRAF HOSTED INSTITUTIONS NON-CG", "HO2 - ICRAF HOSTED INSTITUTIONS NON-CG"),
        new("HP", "Non-CG Hosted Institutions Accounts Payable", "HP - Non-CG Hosted Institutions Accounts Payable"),
        new("INV", "Invoice Registration Supplier", "INV - Invoice Registration Supplier"),
        new("IO", "ICRAF Offices", "IO - ICRAF Offices"),
        new("PN", "Partners", "PN - Partners"),
        new("SN", "Sundry Supplier", "SN - Sundry Supplier")
    };

    public static readonly IReadOnlyList<CodeDescriptionOption> PaymentMethods = new List<CodeDescriptionOption>
    {
        new("IE", "Interbank Electronic Payment", "IE - Interbank Electronic Payment"),
        new("BB", "Transfer by mail", "BB - Transfer by mail"),
        new("CC", "Credit card", "CC - Credit card"),
        new("CH", "Cheque", "CH - Cheque"),
        new("ID", "International Draft", "ID - International Draft"),
        new("IP", "BACS", "IP - BACS")
    };
}
