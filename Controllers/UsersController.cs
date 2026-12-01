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
    [HttpGet]
    public IActionResult All()
    {
        using var c = db.Open();

        return Ok(c.Query("""
            select
                u.id,
                u.full_name as "fullName",
                u.mobile,
                u.email,
                u.role_id as "roleId",
                r.name as "roleName",
                u.is_active as "isActive",
                u.created_at as "createdAt"
            from users u
            join roles r on r.id = u.role_id
            order by u.created_at desc
            """));
    }

    [HttpGet("{id:guid}")]
    public IActionResult One(Guid id)
    {
        using var c = db.Open();

        var x = c.QueryFirstOrDefault("""
            select
                id,
                full_name as "fullName",
                mobile,
                email,
                role_id as "roleId",
                is_active as "isActive"
            from users
            where id = @id
            """, new { id });

        return x is null ? NotFound() : Ok(x);
    }

    [HttpPost]
    public IActionResult Create(CreateUserRequest x)
    {
        if (string.IsNullOrWhiteSpace(x.Password))
            return BadRequest(new { message = "Password is required" });

        using var c = db.Open();

        var passwordHash = BCrypt.Net.BCrypt.HashPassword(x.Password);

        var id = c.ExecuteScalar<Guid>("""
            insert into users
            (
                full_name,
                mobile,
                email,
                password_hash,
                role_id,
                is_active
            )
            values
            (
                @FullName,
                @Mobile,
                @Email,
                @Hash,
                @RoleId,
                @IsActive
            )
            returning id
            """,
            new
            {
                x.FullName,
                x.Mobile,
                x.Email,
                Hash = passwordHash,
                x.RoleId,
                x.IsActive
            });

        return Ok(new { id });
    }

    [HttpPut("{id:guid}")]
    public IActionResult Update(Guid id, UpdateUserRequest x)
    {
        using var c = db.Open();

        if (string.IsNullOrWhiteSpace(x.Password))
        {
            c.Execute("""
                update users
                set
                    full_name = @FullName,
                    mobile = @Mobile,
                    email = @Email,
                    role_id = @RoleId,
                    is_active = @IsActive,
                    updated_at = now()
                where id = @id
                """,
                new
                {
                    x.FullName,
                    x.Mobile,
                    x.Email,
                    x.RoleId,
                    x.IsActive,
                    id
                });
        }
        else
        {
            var passwordHash = BCrypt.Net.BCrypt.HashPassword(x.Password);

            c.Execute("""
                update users
                set
                    full_name = @FullName,
                    mobile = @Mobile,
                    email = @Email,
                    password_hash = @Hash,
                    role_id = @RoleId,
                    is_active = @IsActive,
                    updated_at = now()
                where id = @id
                """,
                new
                {
                    x.FullName,
                    x.Mobile,
                    x.Email,
                    Hash = passwordHash,
                    x.RoleId,
                    x.IsActive,
                    id
                });
        }

        return NoContent();
    }
}