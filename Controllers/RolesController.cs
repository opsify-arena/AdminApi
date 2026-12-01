using Dapper;using Microsoft.AspNetCore.Authorization;using Microsoft.AspNetCore.Mvc;using AdminApi.Services;using AdminApi.Models;
namespace AdminApi.Controllers;
[Authorize][ApiController][Route("api/roles")] public class RolesController(DbService db):ControllerBase{
 [HttpGet] public IActionResult All(){using var c=db.Open();return Ok(c.Query("select id,name,description,is_active as \"isActive\",created_at as \"createdAt\" from roles order by name"));}
 [HttpGet("{id:guid}")] public IActionResult One(Guid id){using var c=db.Open();var x=c.QueryFirstOrDefault("select id,name,description,is_active as \"isActive\" from roles where id=@id",new{id});return x is null?NotFound():Ok(x);}
 [HttpPost] public IActionResult Create(CreateRoleRequest x){using var c=db.Open();var id=c.ExecuteScalar<Guid>("insert into roles(name,description,is_active) values(@Name,@Description,@IsActive) returning id",x);return Ok(new{id});}
 [HttpPut("{id:guid}")] public IActionResult Update(Guid id,UpdateRoleRequest x){using var c=db.Open();c.Execute("update roles set name=@Name,description=@Description,is_active=@IsActive,updated_at=now() where id=@id",new{x.Name,x.Description,x.IsActive,id});return NoContent();}
}
