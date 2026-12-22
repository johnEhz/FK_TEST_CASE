using Npgsql;
using Testcontainers.PostgreSql;

namespace ProntoPago.AcceptanceTests;

/// <summary>
/// Un contenedor <c>postgres:16-alpine</c> por ejecución de pruebas (ADR-019, Testcontainers). Cada <see cref="AcceptanceApp"/> crea su propia
/// base dentro de él, así las pruebas no comparten datos. Requiere Docker. El contenedor lo retira el reaper de Testcontainers.
/// </summary>
public static class PostgresServer
{
    private static readonly Lazy<PostgreSqlContainer> Container = new(() =>
    {
        var container = new PostgreSqlBuilder().WithImage("postgres:16-alpine").WithCleanUp(true).Build();
        container.StartAsync().GetAwaiter().GetResult();
        // xUnit 2 no tiene fixture de ensamblado: se libera al terminar el proceso de pruebas (M-01).
        AppDomain.CurrentDomain.ProcessExit += (_, _) => container.DisposeAsync().AsTask().GetAwaiter().GetResult();
        return container;
    });

    private static string AdminConnection => Container.Value.GetConnectionString();

    /// <summary>Crea una base vacía y devuelve su cadena de conexión.</summary>
    public static string CreateDatabase(string name)
    {
        Run($"CREATE DATABASE \"{name}\"");
        return new NpgsqlConnectionStringBuilder(AdminConnection) { Database = name, Pooling = true, MaxPoolSize = 40 }.ConnectionString;
    }

    /// <summary>Elimina la base de una prueba al terminar (con FORCE para cerrar las conexiones abiertas).</summary>
    public static void RemoveDatabase(string name)
    {
        NpgsqlConnection.ClearAllPools();
        Run($"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)");
    }

    private static void Run(string sql)
    {
        using var admin = new NpgsqlConnection(AdminConnection);
        admin.Open();
        using var cmd = admin.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}
