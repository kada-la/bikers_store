using System.ComponentModel.DataAnnotations;

namespace InventoryManagementSystem.Application.DTOs;

public class Unit4LoginDto
{
    [Required(ErrorMessage = "Username is required.")]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    public string Password { get; set; } = string.Empty;

    public string Client { get; set; } = string.Empty;

    public string AuthMode { get; set; } = "Unit4 application authentication";
}

public class Unit4UserDto
{
    public string Username { get; set; } = string.Empty;
    public string Client { get; set; } = string.Empty;
    public bool IsAuthenticated { get; set; }
    public string? Message { get; set; }
    public string? Token { get; set; }
}
