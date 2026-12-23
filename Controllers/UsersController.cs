
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AdminApi.Services;
using AdminApi.Models;

namespace AdminApi.Controllers;

[Authorize]
[ApiController]
[Route("api/users")]
public class UsersController(DbService db) : ControllerBase
{
    // =========================================================
    // 1. GET: Get All Users / Search Users
    // GET api/users
    // GET api/users?name=John
    // GET api/users?mobile=9876543210
    // GET api/users?roleId=1
    // GET api/users?role=Admin
    // GET api/users?isActive=true
    // =========================================================

    [HttpGet]
    public IActionResult GetAll(
        [FromQuery] string? name,
        [FromQuery] string? mobile,
        [FromQuery] int? roleId,
        [FromQuery] string? role,
        [FromQuery] bool? isActive)
    {
        using var c = db.Open();

        const string sql = """
            SELECT
                u.userid AS "userId",
                u.name AS "fullName",
                u.mobile AS "mobile",
                u.email AS "email",
                u.roleid AS "roleId",
                r.role AS "role",
                u."is_Active" AS "isActive",
                u."createdBy" AS "createdBy",
                u."createdOn" AS "createdOn",
                u."updatedBy" AS "updatedBy",
                u."updatedOn" AS "updatedOn"
            FROM users u
            INNER JOIN roles r ON r.roleid = u.roleid
            WHERE
                (@Name IS NULL OR
                    u.name ILIKE '%' || @Name || '%')
                AND
                (@Mobile IS NULL OR
                    u.mobile ILIKE '%' || @Mobile || '%')
                AND
                (@RoleId IS NULL OR
                    u.roleid = @RoleId)
                AND
                (@Role IS NULL OR
                    r.role ILIKE '%' || @Role || '%')
                AND
                (@IsActive IS NULL OR
                    u."is_Active" = @IsActive)
            ORDER BY u.userid DESC;
            """;

        var result = c.Query(sql, new
        {
            Name = string.IsNullOrWhiteSpace(name) ? null : name.Trim(),
            Mobile = string.IsNullOrWhiteSpace(mobile) ? null : mobile.Trim(),
            RoleId = roleId,
            Role = string.IsNullOrWhiteSpace(role) ? null : role.Trim(),
            IsActive = isActive
        }).ToList();

        return Ok(new
        {
            success = true,
            totalRecords = result.Count,
            data = result
        });
    }


    // =========================================================
    // 2. GET: Get User By ID
    // GET api/users/10001
    // =========================================================

    [HttpGet("{id:int}")]
    public IActionResult GetById(int id)
    {
        using var c = db.Open();

        const string sql = """
            SELECT
                u.userid AS "userId",
                u.name AS "fullName",
                u.mobile AS "mobile",
                u.email AS "email",
                u.roleid AS "roleId",
                r.role AS "role",
                u."is_Active" AS "isActive",
                u."createdBy" AS "createdBy",
                u."createdOn" AS "createdOn",
                u."updatedBy" AS "updatedBy",
                u."updatedOn" AS "updatedOn"
            FROM users u
            INNER JOIN roles r ON r.roleid = u.roleid
            WHERE u.userid = @Id;
            """;

        var user = c.QueryFirstOrDefault(sql, new { Id = id });

        if (user == null)
            return NotFound(new
            {
                success = false,
                message = "User not found"
            });

        return Ok(new
        {
            success = true,
            data = user
        });
    }


    // =========================================================
    // 3. POST: Create New User
    // POST api/users
    // =========================================================

    [HttpPost]
    public IActionResult Create([FromBody] CreateUserRequest x)
    {
        if (x == null)
            return BadRequest(new
            {
                message = "User details are required"
            });

        if (string.IsNullOrWhiteSpace(x.FullName))
            return BadRequest(new
            {
                message = "Full name is required"
            });

        if (string.IsNullOrWhiteSpace(x.Password))
            return BadRequest(new
            {
                message = "Password is required"
            });

        using var c = db.Open();
        using var tx = c.BeginTransaction();

        try
        {
            // Always fetch role name from roles table
            var roleName = c.ExecuteScalar<string>("""
                SELECT role
                FROM roles
                WHERE roleid = @RoleId
                  AND "is_Active" = TRUE
                """,
                new { x.RoleId }, tx);

            if (roleName == null)
                return BadRequest(new
                {
                    message = "Invalid or inactive role"
                });

            // Check duplicate mobile/email
            var duplicate = c.ExecuteScalar<bool>("""
                SELECT EXISTS (
                    SELECT 1
                    FROM users
                    WHERE mobile = @Mobile
                       OR (
                            @Email IS NOT NULL
                            AND LOWER(email) = LOWER(@Email)
                       )
                )
                """,
                new
                {
                    x.Mobile,
                    Email = string.IsNullOrWhiteSpace(x.Email)
                        ? null : x.Email.Trim()
                }, tx);

            if (duplicate)
                return Conflict(new
                {
                    message = "Mobile number or email already exists"
                });

            var passwordHash =
                BCrypt.Net.BCrypt.HashPassword(x.Password);

            var userId = c.ExecuteScalar<int>("""
                INSERT INTO users
                (
                    name,
                    mobile,
                    email,
                    password,
                    roleid,
                    role,
                    "is_Active",
                    "createdBy",
                    "createdOn"
                )
                VALUES
                (
                    @Name,
                    @Mobile,
                    @Email,
                    @Password,
                    @RoleId,
                    @Role,
                    @IsActive,
                    @CreatedBy,
                    NOW()
                )
                RETURNING userid;
                """,
                new
                {
                    Name = x.FullName.Trim(),
                    x.Mobile,
                    Email = string.IsNullOrWhiteSpace(x.Email)
                        ? null : x.Email.Trim(),
                    Password = passwordHash,
                    x.RoleId,
                    Role = roleName,
                    x.IsActive,
                    CreatedBy = User.Identity?.Name ?? "system"
                }, tx);

            tx.Commit();

            return Ok(new
            {
                success = true,
                message = "User created successfully",
                userId
            });
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }


    // =========================================================
    // 4. PUT: Update Existing User
    // PUT api/users/10001
    // =========================================================

    [HttpPut("{id:int}")]
    public IActionResult Update(int id, [FromBody] UpdateUserRequest x)
    {
        if (x == null)
            return BadRequest(new
            {
                message = "User details are required"
            });

        if (string.IsNullOrWhiteSpace(x.FullName))
            return BadRequest(new
            {
                message = "Full name is required"
            });

        using var c = db.Open();
        using var tx = c.BeginTransaction();

        try
        {
            // Check whether user exists
            var existingUser = c.ExecuteScalar<int?>("""
                SELECT userid
                FROM users
                WHERE userid = @Id
                """, new { Id = id }, tx);

            if (existingUser == null)
                return NotFound(new
                {
                    message = "User not found"
                });

            // Fetch role name from roles table
            var roleName = c.ExecuteScalar<string>("""
                SELECT role
                FROM roles
                WHERE roleid = @RoleId
                  AND "is_Active" = TRUE
                """,
                new { x.RoleId }, tx);

            if (roleName == null)
                return BadRequest(new
                {
                    message = "Invalid or inactive role"
                });

            // Check duplicate mobile/email excluding current user
            var duplicate = c.ExecuteScalar<bool>("""
                SELECT EXISTS (
                    SELECT 1
                    FROM users
                    WHERE userid <> @Id
                      AND (
                          mobile = @Mobile
                          OR (
                              @Email IS NOT NULL
                              AND LOWER(email) = LOWER(@Email)
                          )
                      )
                )
                """,
                new
                {
                    Id = id,
                    x.Mobile,
                    Email = string.IsNullOrWhiteSpace(x.Email)
                        ? null : x.Email.Trim()
                }, tx);

            if (duplicate)
                return Conflict(new
                {
                    message = "Mobile number or email already exists"
                });

            // Password is optional during update
            string? passwordHash = null;

            if (!string.IsNullOrWhiteSpace(x.Password))
            {
                passwordHash =
                    BCrypt.Net.BCrypt.HashPassword(x.Password);
            }

            var affected = c.Execute("""
                UPDATE users
                SET
                    name = @Name,
                    mobile = @Mobile,
                    email = @Email,
                    roleid = @RoleId,
                    role = @Role,
                    "is_Active" = @IsActive,
                    password = COALESCE(@Password, password),
                    "updatedBy" = @UpdatedBy,
                    "updatedOn" = NOW()
                WHERE userid = @Id;
                """,
                new
                {
                    Id = id,
                    Name = x.FullName.Trim(),
                    x.Mobile,
                    Email = string.IsNullOrWhiteSpace(x.Email)
                        ? null : x.Email.Trim(),
                    x.RoleId,
                    Role = roleName,
                    x.IsActive,
                    Password = passwordHash,
                    UpdatedBy = User.Identity?.Name ?? "system"
                }, tx);

            if (affected == 0)
                return NotFound(new
                {
                    message = "User not found"
                });

            tx.Commit();

            return Ok(new
            {
                success = true,
                message = "User updated successfully",
                userId = id
            });
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }
}
