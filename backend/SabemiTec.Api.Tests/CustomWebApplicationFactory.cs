using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SabemiTec.Api.Data;

namespace SabemiTec.Api.Tests;

/// <summary>
/// Sobe a API inteira em memória (pipeline HTTP real, middleware de ApiKey real,
/// BackgroundService real) trocando apenas o provider do EF Core de SQL Server para
/// SQLite in-memory — assim os testes não dependem de Docker/SQL Server disponível.
/// A conexão SQLite fica aberta durante toda a vida da factory para preservar o
/// banco em memória entre requisições do mesmo teste.
/// </summary>
public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string ApiKeyValida = "chave-de-teste";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public CustomWebApplicationFactory()
    {
        _connection.Open();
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
            services.AddDbContext<AppDbContext>(options => options.UseSqlite(_connection));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _connection.Dispose();
        }
    }
}
