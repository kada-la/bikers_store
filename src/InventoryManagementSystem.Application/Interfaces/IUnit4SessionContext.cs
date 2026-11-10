namespace InventoryManagementSystem.Application.Interfaces;

public interface IUnit4SessionContext
{
    string? Username { get; set; }
    string? Password { get; set; }
    string? Client { get; set; }
    bool IsAuthenticated => !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(Password);
}
