using Dapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using AdminApi.Services;
using AdminApi.Models;

namespace AdminApi.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(DbService db, IConfiguration cfg) : ControllerBase
{
    [HttpPost("login")]
    public IActionResult Login(LoginRequest x)
    {
        if (x == null)
        {
            return BadRequest(new
            {
                message = "Login request is required"
            });
        }

        if (string.IsNullOrWhiteSpace(x.Login))
        {
            return BadRequest(new
            {
                message = "Mobile or email is required"
            });
        }

        if (string.IsNullOrWhiteSpace(x.Password))
        {
            return BadRequest(new
            {
                message = "Password is required"
            });
        }

        try
        {
            using var c = db.Open();

            // Get user from Supabase
            var user = c.QueryFirstOrDefault<LoginUser>(
                """
                SELECT
                    u.userid AS "Id",
                    u.name AS "FullName",
                    u.email AS "Email",
                    u.mobile AS "Mobile",
                    u.password AS "PasswordHash",
                    u."is_Active" AS "IsActive",
                    u.roleid AS "RoleId",
                    r."role" AS "RoleName"
                FROM users u
                LEFT JOIN roles r
                    ON r.roleid = u.roleid
                WHERE u.email = @Login
                   OR u.mobile = @Login
                   OR u.userid::text = @Login
                LIMIT 1
                """,
                new
                {
                    Login = x.Login.Trim()
                }
            );

            // ---------------------------------------------------------
            // USER NOT FOUND
            // ---------------------------------------------------------
            if (user == null)
            {
                return Unauthorized(new
                {
                    message = "User not found"
                });
            }

            // ---------------------------------------------------------
            // ACTIVE CHECK
            // ---------------------------------------------------------
            if (!user.IsActive)
            {
                return Unauthorized(new
                {
                    message = "User account is inactive"
                });
            }

            // ---------------------------------------------------------
            // PASSWORD CHECK
            // ---------------------------------------------------------
            if (string.IsNullOrWhiteSpace(user.PasswordHash))
            {
                return Unauthorized(new
                {
                    message = "Password is not configured"
                });
            }

            bool passwordValid;

            // Your existing database contains BOTH possible formats:
            //
            // BCrypt:
            // $2a$...
            //
            // Plain text:
            // Ajay@9090
            //
            // For now this supports both so your existing test data
            // can work. Plain-text passwords should NOT be used
            // in production.
            if (user.PasswordHash.StartsWith("$2a$") ||
                user.PasswordHash.StartsWith("$2b$") ||
                user.PasswordHash.StartsWith("$2y$"))
            {
                passwordValid = BCrypt.Net.BCrypt.Verify(
                    x.Password,
                    user.PasswordHash
                );
            }
            else
            {
                // TEMPORARY support for your current Supabase data.
                passwordValid = x.Password == user.PasswordHash;
            }

            if (!passwordValid)
            {
                return Unauthorized(new
                {
                    message = "Invalid password"
                });
            }

            // ---------------------------------------------------------
            // JWT SETTINGS
            // ---------------------------------------------------------
            var jwt = cfg.GetSection("Jwt");

            var keyValue = jwt["Key"];

            if (string.IsNullOrWhiteSpace(keyValue))
            {
                return StatusCode(500, new
                {
                    message = "JWT Key is missing from appsettings.json"
                });
            }

            var issuer = jwt["Issuer"] ?? "AdminApi";
            var audience = jwt["Audience"] ?? "AdminAngular";

            int minutes = 60;

            if (int.TryParse(jwt["Minutes"], out var configuredMinutes))
            {
                minutes = configuredMinutes;
            }

            // ---------------------------------------------------------
            // ROLE
            // ---------------------------------------------------------
            var roleName = string.IsNullOrWhiteSpace(user.RoleName)
                ? "User"
                : user.RoleName;

            // ---------------------------------------------------------
            // JWT CLAIMS
            // ---------------------------------------------------------
            var claims = new[]
                     {
                        new Claim(JwtRegisteredClaimNames.Sub,
                            user.Id.ToString()),

                        new Claim("userid",
                            user.Id.ToString()),

                        new Claim("roleId",
                            user.RoleId.ToString()),

                        new Claim(ClaimTypes.Name,
                            user.FullName ?? ""),

                        new Claim(ClaimTypes.Email,
                            user.Email ?? ""),

                        new Claim(ClaimTypes.MobilePhone,
                            user.Mobile ?? ""),

                        new Claim(ClaimTypes.Role,
                            user.RoleName ?? "User")
                    };
            // ---------------------------------------------------------
            // CREATE JWT
            // ---------------------------------------------------------
            var key = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(keyValue)
            );

            var credentials = new SigningCredentials(
                key,
                SecurityAlgorithms.HmacSha256
            );

            var token = new JwtSecurityToken(
                issuer: issuer,
                audience: audience,
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(minutes),
                signingCredentials: credentials
            );

            var tokenString =
                new JwtSecurityTokenHandler().WriteToken(token);

            // ---------------------------------------------------------
            // SUCCESS
            // ---------------------------------------------------------
            return Ok(new
            {
                message = "Login successful",

                token = tokenString,

                user = new
                {
                    id = user.Id,
                    name = user.FullName,
                    email = user.Email,
                    mobile = user.Mobile,
                    role = roleName
                }
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new
            {
                message = "Login failed",
                error = ex.Message
            });
        }
    }
}


// ================================================================
// DATABASE USER MODEL
// ================================================================

public class LoginUser
{
    public int Id { get; set; }

    public string? FullName { get; set; }

    public string? Email { get; set; }

    public string? Mobile { get; set; }

    public string? PasswordHash { get; set; }

    public bool IsActive { get; set; }

    public long RoleId { get; set; }

    public string? RoleName { get; set; }
}
