namespace SabemiTec.Api.Middleware;

/// <summary>
/// Validação simples de segurança para os endpoints de webhook: exige o header
/// "X-Api-Key" com o valor configurado em Security:ApiKey. Só se aplica a rotas
/// sob /webhooks — o dashboard (api/pagamentos, api/contratos) não passa por aqui.
/// </summary>
public class ApiKeyMiddleware
{
    private const string HeaderName = "X-Api-Key";

    private readonly RequestDelegate _next;
    private readonly ILogger<ApiKeyMiddleware> _logger;

    public ApiKeyMiddleware(RequestDelegate next, ILogger<ApiKeyMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IConfiguration configuration)
    {
        if (!context.Request.Path.StartsWithSegments("/webhooks"))
        {
            await _next(context);
            return;
        }

        var apiKeyEsperada = configuration["Security:ApiKey"];

        if (string.IsNullOrEmpty(apiKeyEsperada))
        {
            _logger.LogError("Security:ApiKey não está configurada. Recusando requisição por segurança.");
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsJsonAsync(new { erro = "ApiKey não configurada no servidor." });
            return;
        }

        var apiKeyRecebida = context.Request.Headers[HeaderName].ToString();

        if (string.IsNullOrEmpty(apiKeyRecebida) ||
            !string.Equals(apiKeyRecebida, apiKeyEsperada, StringComparison.Ordinal))
        {
            _logger.LogWarning("Requisição rejeitada em {Path}: header {Header} ausente ou inválido.", context.Request.Path, HeaderName);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { erro = "ApiKey inválida ou ausente. Envie o header X-Api-Key." });
            return;
        }

        await _next(context);
    }
}
