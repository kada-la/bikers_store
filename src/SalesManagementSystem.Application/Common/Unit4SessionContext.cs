using SalesManagementSystem.Application.Interfaces;

namespace SalesManagementSystem.Application.Common;

public class Unit4SessionContext : IUnit4SessionContext
{
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? Client { get; set; }
}
