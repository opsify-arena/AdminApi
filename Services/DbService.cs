using Npgsql;
namespace AdminApi.Services;
public class DbService(IConfiguration config){
 public NpgsqlConnection Open(){var c=new NpgsqlConnection(config.GetConnectionString("DefaultConnection"));c.Open();return c;}
}
