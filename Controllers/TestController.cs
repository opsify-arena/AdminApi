using Dapper;
using Microsoft.AspNetCore.Mvc;
using AdminApi.Services;

namespace AdminApi.Controllers;

[ApiController]
[Route("api/test")]
public class TestController(DbService db) : ControllerBase
{
    [HttpGet("db")]
    public IActionResult TestDatabase()
    {
        try
        {
            using var connection = db.Open();

            var result = connection.QuerySingle<int>(
                "SELECT 1"
            );

            return Ok(new
            {
                connected = result == 1,
                message = "ASP.NET API is connected to Supabase PostgreSQL"
            });
        }
        catch (Exception ex)
        { 
            return StatusCode(500, new
            {
                connected = false,
                message = "Database connection failed",
                error = ex.Message
            });
        }
    }
}