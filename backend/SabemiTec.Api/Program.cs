using Microsoft.EntityFrameworkCore;
using SabemiTec.Api.Data;
using SabemiTec.Api.Middleware;
using SabemiTec.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Fila em memória + worker de background que processa a regra de negócio "pesada"
// sem bloquear a resposta do endpoint de webhook (ver Services/).
builder.Services.AddSingleton<PaymentProcessingQueue>();
builder.Services.AddHostedService<PaymentProcessingBackgroundService>();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? new[] { "http://localhost:5173" };

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

var app = builder.Build();

// Cria o schema automaticamente se ele ainda não existir. Suficiente para o escopo
// desta avaliação; num projeto real isso seria substituído por EF Core Migrations
// (dotnet ef migrations add InicialCreate / dotnet ef database update), que também
// já está pronto para uso aqui — basta trocar EnsureCreated() por Migrate().
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
}

app.UseCors("Frontend");

// Só valida ApiKey para requisições em /webhooks/* — ver Middleware/ApiKeyMiddleware.cs
app.UseMiddleware<ApiKeyMiddleware>();

app.MapControllers();

app.Run();
