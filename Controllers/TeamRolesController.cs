
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AdminApi.Services;

namespace AdminApi.Controllers;

[Authorize]
[ApiController]
[Route("api/teamroles")]
public class TeamRolesController(DbService db) : ControllerBase
{
	// GET: api/teamroles
	[HttpGet]
	public IActionResult All()
	{
		using var c = db.Open();

		var result = c.Query("""
            SELECT
                "tmRoleId" AS "tmRoleId",
                "tmRole" AS "tmRole",
                "tmDescription" AS "tmDescription",
                "tmStatus" AS "tmStatus",
                "tmCreatedBy" AS "tmCreatedBy",
                "rtmCreatedOn" AS "rtmCreatedOn",
                "tmUpdatedBy" AS "tmUpdatedBy",
                "tmUpdatedOn" AS "tmUpdatedOn"
            FROM tmroles
            ORDER BY "tmRoleId"
            """);

		return Ok(result);
	}

	// GET: api/teamroles/1
	[HttpGet("{id}")]
	public IActionResult One(string id)
	{
		using var c = db.Open();

		var result = c.QueryFirstOrDefault("""
            SELECT
                "tmRoleId" AS "tmRoleId",
                "tmRole" AS "tmRole",
                "tmDescription" AS "tmDescription",
                "tmStatus" AS "tmStatus",
                "tmCreatedBy" AS "tmCreatedBy",
                "rtmCreatedOn" AS "rtmCreatedOn",
                "tmUpdatedBy" AS "tmUpdatedBy",
                "tmUpdatedOn" AS "tmUpdatedOn"
            FROM tmroles
            WHERE "tmRoleId" = @id
            """, new { id });

		return result == null
			? NotFound(new { message = "Team role not found" })
			: Ok(result);
	}

	// POST: api/teamroles
	[HttpPost]
	public IActionResult Create(CreateTeamRoleRequest x)
	{
		if (string.IsNullOrWhiteSpace(x.TmRole))
			return BadRequest(new { message = "Team role name is required" });

		using var c = db.Open();

		var exists = c.ExecuteScalar<bool>("""
            SELECT EXISTS(
                SELECT 1
                FROM tmroles
                WHERE LOWER(TRIM("tmRole")) = LOWER(TRIM(@TmRole))
            )
            """, x);

		if (exists)
			return Conflict(new { message = "Team role already exists" });

		var roleId = c.ExecuteScalar<string>("""
				INSERT INTO tmroles
					("tmRole", "tmDescription", "tmStatus",
					 "tmCreatedBy", "rtmCreatedOn")
				VALUES
					(@TmRole, @TmDescription, @TmStatus,
					 @CreatedBy, NOW())
				RETURNING "tmRoleId"
				""", new
					{
						x.TmRole,
						x.TmDescription,
						x.TmStatus,
						CreatedBy = User.Identity?.Name ?? "system"
		});

		return Ok(new
		{
			message = "Team role created successfully",
			tmRoleId = roleId
		});
	}

	// PUT: api/teamroles/1
	[HttpPut("{id}")]
	public IActionResult Update(string id, UpdateTeamRoleRequest x)
	{
		if (string.IsNullOrWhiteSpace(x.TmRole))
			return BadRequest(new { message = "Team role name is required" });

		using var c = db.Open();

		var exists = c.ExecuteScalar<bool>("""
            SELECT EXISTS(
                SELECT 1
                FROM tmroles
                WHERE "tmRoleId" = @id
            )
            """, new { id });

		if (!exists)
			return NotFound(new { message = "Team role not found" });

		var duplicate = c.ExecuteScalar<bool>("""
            SELECT EXISTS(
                SELECT 1
                FROM tmroles
                WHERE LOWER(TRIM("tmRole")) = LOWER(TRIM(@TmRole))
                  AND "tmRoleId" <> @id
            )
            """, new { x.TmRole, id });

		if (duplicate)
			return Conflict(new { message = "Team role already exists" });

		c.Execute("""
            UPDATE tmroles
            SET
                "tmRole" = @TmRole,
                "tmDescription" = @TmDescription,
                "tmStatus" = @TmStatus,
                "tmUpdatedBy" = @UpdatedBy,
                "tmUpdatedOn" = NOW()
            WHERE "tmRoleId" = @id
            """, new
		{
			x.TmRole,
			x.TmDescription,
			x.TmStatus,
			id,
			UpdatedBy = User.Identity?.Name ?? "system"
		});

		return Ok(new
		{
			message = "Team role updated successfully"
		});
	}
}

// CREATE REQUEST MODEL
public class CreateTeamRoleRequest
{
	public string TmRole { get; set; } = string.Empty;

	public string? TmDescription { get; set; }

	public bool TmStatus { get; set; } = true;
}

// UPDATE REQUEST MODEL
public class UpdateTeamRoleRequest
{
	public string TmRole { get; set; } = string.Empty;

	public string? TmDescription { get; set; }

	public bool TmStatus { get; set; } = true;
}
