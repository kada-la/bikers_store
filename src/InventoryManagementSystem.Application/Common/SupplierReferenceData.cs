using System.Collections.Generic;

namespace InventoryManagementSystem.Application.Common;

public record CodeDescriptionOption(string Code, string Description, string DisplayText);

public static class SupplierReferenceData
{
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
