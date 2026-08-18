using System.Data.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SabemiTec.Api.Data;

namespace SabemiTec.Api.Tests;

/// <summary>
/// Sobe a API inteira em memória (pipeline HTTP real, middleware de ApiKey real,
/// BackgroundService real) trocando apenas o provider do EF Core de SQL Server para
/// SQLite in-memory — assim os testes não dependem de Docker/SQL Server disponível.
///
/// Usa um banco in-memory de "shared cache" identificado por nome (connection
/// string), não uma única instância de <see cref="SqliteConnection"/> compartilhada:
/// Microsoft.Data.Sqlite não é thread-safe para uso concorrente da mesma conexão já
/// aberta por múltiplas threads, o que causava falhas intermitentes
/// ("unable to delete/modify user-function due to active statements") no teste de
/// 10 requisições simultâneas. Com o shared cache, cada requisição abre a sua
/// própria conexão, e todas enxergam o mesmo banco em memória.
/// </summary>
public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string ApiKeyValida = "chave-de-teste";

    private readonly string _connectionString = $"Data Source=sabemitec-tests-{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
    private readonly SqliteConnection _keepAliveConnection;

    public CustomWebApplicationFactory()
    {
        // Enquanto pelo menos uma conexão ao banco compartilhado em memória estiver
        // aberta, o SQLite não descarta os dados entre uma requisição e outra. Esta
        // conexão existe só para "segurar" o banco vivo durante a vida da factory —
        // nenhuma query passa por ela.
        _keepAliveConnection = new SqliteConnection(_connectionString);
        _keepAliveConnection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Security:ApiKey"] = ApiKeyValida
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.AddDbContext<AppDbContext>(options => options
                .UseSqlite(_connectionString)
                .AddInterceptors(new BusyTimeoutInterceptor()));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _keepAliveConnection.Dispose();
        }
    }

    /// <summary>
    /// SQLite permite só um escritor por vez. Sem busy_timeout, uma escrita que
    /// encontra o banco travado por outra falha na hora ("database is locked") em
    /// vez de esperar — o que tornaria o teste de concorrência instável mesmo com
    /// conexões separadas. Aplicado a cada conexão nova que o EF Core abre.
    /// </summary>
    private sealed class BusyTimeoutInterceptor : DbConnectionInterceptor
    {
        public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
        {
            ExecutePragma(connection);
        }

        public override async Task ConnectionOpenedAsync(
            DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            await ExecutePragmaAsync(connection, cancellationToken);
        }

        private static void ExecutePragma(DbConnection connection)
        {
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA busy_timeout = 5000;";
            command.ExecuteNonQuery();
        }

        private static async Task ExecutePragmaAsync(DbConnection connection, CancellationToken ct)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA busy_timeout = 5000;";
            await command.ExecuteNonQueryAsync(ct);
        }
    }
}
