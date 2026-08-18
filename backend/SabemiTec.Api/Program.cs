using Microsoft.EntityFrameworkCore;
using SabemiTec.Api.Data;
using SabemiTec.Api.Middleware;
using SabemiTec.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Sabemi TEC — Webhooks de Pagamento",
        Version = "v1",
        Description = "Recebe notificações de pagamento de um banco parceiro, garante idempotência e expõe o status para o painel administrativo. " +
                      "Endpoints sob /webhooks exigem o header X-Api-Key."
    });

    options.AddSecurityDefinition("ApiKey", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Name = "X-Api-Key",
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Description = "Chave exigida pelos endpoints /webhooks/*. Configurada em Security:ApiKey."
    });

    options.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference { Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme, Id = "ApiKey" }
            },
            Array.Empty<string>()
        }
    });

    var xmlFile = $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }
});

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Fila em memória + worker de background que processa a regra de negócio "pesada"
// sem bloquear a resposta do endpoint de webhook (ver Services/).
builder.Services.AddSingleton<PaymentProcessingQueue>();
builder.Services.AddHostedService<PaymentProcessingBackgroundService>();

// Camada de aplicação: controller e background service dependem só das interfaces
// (DIP), não das implementações concretas.
builder.Services.AddScoped<IWebhookPagamentoService, WebhookPagamentoService>();
builder.Services.AddSingleton<IRegraNegocioPagamentoValidator, RegraNegocioPagamentoValidator>();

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

// Swagger fica disponível sempre (não só em Development) para facilitar a avaliação
// deste projeto de teste técnico. Numa API real exposta publicamente, isso ficaria
// restrito a app.Environment.IsDevelopment().
app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "Sabemi TEC API v1");
    options.RoutePrefix = "swagger";
});

// Aplica as EF Core Migrations pendentes automaticamente no startup (cria o banco na
// primeira execução e atualiza o schema nas seguintes). Ver pasta Migrations/.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    if (db.Database.IsSqlServer())
    {
        db.Database.Migrate();
    }
    else
    {
        // Os testes de integração (SabemiTec.Api.Tests) substituem o provider por
        // SQLite in-memory para não depender de um SQL Server/Docker disponível.
        // As migrations foram geradas visando o SQL Server, então aqui usamos
        // EnsureCreated a partir do model em vez de reaplicá-las noutro provider.
        db.Database.EnsureCreated();
    }
}

app.UseCors("Frontend");

// Só valida ApiKey para requisições em /webhooks/* — ver Middleware/ApiKeyMiddleware.cs
app.UseMiddleware<ApiKeyMiddleware>();

app.MapControllers();

app.Run();

/// <summary>Torna a classe Program acessível ao WebApplicationFactory usado em SabemiTec.Api.Tests.</summary>
public partial class Program { }
