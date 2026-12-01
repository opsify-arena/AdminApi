namespace AdminApi.Models;
public record LoginRequest(string Login,string Password);
public record CreateRoleRequest(string Name,string? Description,bool IsActive=true);
public record UpdateRoleRequest(string Name,string? Description,bool IsActive=true);
public record CreateUserRequest(string FullName,string? Mobile,string? Email,string? Password,Guid RoleId,bool IsActive=true);
public record UpdateUserRequest(string FullName,string? Mobile,string? Email,string? Password,Guid RoleId,bool IsActive=true);
