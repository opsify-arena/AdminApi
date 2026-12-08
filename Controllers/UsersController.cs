
//using AdminApi.Models;
//using AdminApi.Services;
//using Microsoft.AspNetCore.Authorization;
//using Microsoft.AspNetCore.Mvc;

//using var c = db.Open();

//using var tx = c.BeginTransaction();

//try
//{
//    var role = c.QueryFirstOrDefault("""
//        SELECT "roleId", "role"
//        FROM roles
//        WHERE "roleId" = @RoleId
//          AND "is_Active" = TRUE
//        """,
//        new { x.RoleId }, tx);

//    if (role == null)
//        return BadRequest(new
//        {
//            message = "Invalid or inactive role"
//        });

//    var duplicate = c.ExecuteScalar<bool>("""
//        SELECT EXISTS (
//            SELECT 1
//            FROM users
//            WHERE mobile = @Mobile
//               OR LOWER(email) = LOWER(@Email)
//        )
//        """, new
//    {
//        x.Mobile,
//        x.Email
//    }, tx);

//    if (duplicate)
//        return Conflict(new
//        {
//            message = "Mobile number or email already exists"
//        });

//    var passwordHash =
//        BCrypt.Net.BCrypt.HashPassword(x.Password);

//    var userId = c.ExecuteScalar<int>("""
//        INSERT INTO users
//        (
//            name,
//            mobile,
//            email,
//            password,
//            roleid,
//            role,
//            "is_Active",
//            "createdBy",
//            "createdOn"
//        )
//        VALUES
//        (
//            @Name,
//            @Mobile,
//            @Email,
//            @Password,
//            @RoleId,
//            @Role,
//            @IsActive,
//            @CreatedBy,
//            NOW()
//        )
//        RETURNING userid
//        """,
//        new
//        {
//            Name = x.FullName,
//            x.Mobile,
//            x.Email,
//            Password = passwordHash,
//            x.RoleId,
//            Role = (string)role.role,
//            x.IsActive,
//            CreatedBy = User.Identity?.Name ?? "system"
//        }, tx);

//    tx.Commit();

//    return Ok(new
//    {
//        message = "User created successfully",
//        userid = userId
//    });
//}
//catch
//{
//    tx.Rollback();
//    throw;
//}


//===================================================================================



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
    [HttpPost]
    public IActionResult Create(CreateUserRequest x)
    {
        if (x == null)
            return BadRequest(new { message = "User details are required" });

        if (string.IsNullOrWhiteSpace(x.FullName))
            return BadRequest(new { message = "Full name is required" });

        if (string.IsNullOrWhiteSpace(x.Password))
            return BadRequest(new { message = "Password is required" });

        using var c = db.Open();
        using var tx = c.BeginTransaction();

        try
        {
            var role = c.QueryFirstOrDefault("""
                SELECT "roleId", "role"
                FROM roles
                WHERE "roleId" = @RoleId
                  AND "is_Active" = TRUE
                """,
                new { x.RoleId }, tx);

            if (role == null)
                return BadRequest(new
                {
                    message = "Invalid or inactive role"
                });

            var duplicate = c.ExecuteScalar<bool>("""
                SELECT EXISTS (
                    SELECT 1
                    FROM users
                    WHERE mobile = @Mobile
                       OR LOWER(email) = LOWER(@Email)
                )
                """, new
            {
                x.Mobile,
                x.Email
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
                RETURNING userid
                """,
                new
                {
                    Name = x.FullName,
                    x.Mobile,
                    x.Email,
                    Password = passwordHash,
                    x.RoleId,
                    Role = (string)role.role,
                    x.IsActive,
                    CreatedBy = User.Identity?.Name ?? "system"
                }, tx);

            tx.Commit();

            return Ok(new
            {
                message = "User created successfully",
                userid = userId
            });
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }
}
