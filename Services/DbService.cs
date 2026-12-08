using Npgsql;

namespace AdminApi.Services;

public class DbService(IConfiguration configuration)
{
    public NpgsqlConnection Open()
    {
        var connectionString = configuration.GetConnectionString("SupabaseConnection");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:SupabaseConnection is missing from configuration.");
        }

        var connection = new NpgsqlConnection(connectionString);
        connection.Open();

        return connection;
    }
}
