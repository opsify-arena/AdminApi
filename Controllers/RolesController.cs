
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AdminApi.Services;
using AdminApi.Models;

namespace AdminApi.Controllers;

[Authorize]
[ApiController]
[Route("api/roles")]
public class RolesController(DbService db) : ControllerBase
{
    [HttpGet]
    public IActionResult All()
    {
        using var c = db.Open();

        var result = c.Query("""
            SELECT
                "roleid" AS "roleId",
                "role" AS "role",
                description,
                "is_Active" AS "isActive",
                "createdBy" AS "createdBy",
                "createdOn" AS "createdOn",
                "updatedBy" AS "updatedBy",
                "updatedOn" AS "updatedOn"
            FROM roles
            ORDER BY "roleid"
            """);

        return Ok(result);
    }

    [HttpGet("{id:long}")]
    public IActionResult One(long id)
    {
        using var c = db.Open();

        var result = c.QueryFirstOrDefault("""
            SELECT
                "roleid" AS "roleId",
                "role" AS "role",
                description,
                "is_Active" AS "isActive",
                "createdBy" AS "createdBy",
                "createdOn" AS "createdOn",
                "updatedBy" AS "updatedBy",
                "updatedOn" AS "updatedOn"
            FROM roles
            WHERE "roleid" = @id
            """, new { id });

        return result == null ? NotFound() : Ok(result);
    }

    [HttpPost]
    public IActionResult Create(CreateRoleRequest x)
    {
        if (string.IsNullOrWhiteSpace(x.Name))
            return BadRequest(new { message = "Role name is required" });

        using var c = db.Open();

        var exists = c.ExecuteScalar<bool>("""
            SELECT EXISTS(
                SELECT 1 FROM roles
                WHERE LOWER(TRIM("role")) = LOWER(TRIM(@Name))
            )
            """, x);

        if (exists)
            return Conflict(new { message = "Role already exists" });

        var roleId = c.ExecuteScalar<long>("""
            INSERT INTO roles
                ("role", description, "is_Active",
                 "createdBy", "createdOn")
            VALUES
                (@Name, @Description, @IsActive,
                 @CreatedBy, NOW())
            RETURNING "roleid"
            """, new
        {
            x.Name,
            x.Description,
            x.IsActive,
            CreatedBy = User.Identity?.Name ?? "system"
        });

        return Ok(new
        {
            message = "Role created successfully",
            roleId
        });
    }

    [HttpPut("{id:long}")]
    public IActionResult Update(long id, UpdateRoleRequest x)
    {
        if (string.IsNullOrWhiteSpace(x.Name))
            return BadRequest(new { message = "Role name is required" });

        using var c = db.Open();

        var exists = c.ExecuteScalar<bool>("""
            SELECT EXISTS(
                SELECT 1 FROM roles
                WHERE "roleid" = @id
            )
            """, new { id });

        if (!exists)
            return NotFound(new { message = "Role not found" });

        var duplicate = c.ExecuteScalar<bool>("""
            SELECT EXISTS(
                SELECT 1 FROM roles
                WHERE LOWER(TRIM("role")) = LOWER(TRIM(@Name))
                  AND "roleid" <> @id
            )
            """, new { x.Name, id });

        if (duplicate)
            return Conflict(new { message = "Role name already exists" });

        c.Execute("""
            UPDATE roles
            SET
                "role" = @Name,
                description = @Description,
                "is_Active" = @IsActive,
                "updatedBy" = @UpdatedBy,
                "updatedOn" = NOW()
            WHERE "roleid" = @id
            """, new
        {
            x.Name,
            x.Description,
            x.IsActive,
            id,
            UpdatedBy = User.Identity?.Name ?? "system"
        });

        //return NoContent();

        return Ok(new
        {
            message = "Role updated successfully"
            
        });
    }
}
