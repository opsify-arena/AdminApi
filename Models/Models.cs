
namespace AdminApi.Models;

public record LoginRequest(
    string Login,
    string Password
);

public record CreateRoleRequest(
    string Name,
    string? Description,
    bool IsActive = true
);

public record UpdateRoleRequest(
    string Name,
    string? Description,
    bool IsActive = true
);

public record CreateUserRequest(
    string FullName,
    string? Mobile,
    string? Email,
    string Password,
    long RoleId,
    bool IsActive = true
);



public class UpdateUserRequest
{
    public string FullName { get; set; } = string.Empty;

    public string Mobile { get; set; } = string.Empty;

    public string? Email { get; set; }

    public int RoleId { get; set; }

    public bool IsActive { get; set; }

    // Optional: Password remains unchanged if not provided
    public string? Password { get; set; }
}
