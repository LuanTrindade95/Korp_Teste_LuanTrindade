using Microsoft.AspNetCore.Mvc;

namespace Estoque.Api.Infrastructure;

/// <summary>
/// Middleware que materializa a falha simulada. Afeta apenas os endpoints de negócio e o
/// health check — os endpoints de diagnóstico continuam respondendo, senão seria impossível
/// desligar a simulação depois de ligá-la.
/// </summary>
public sealed class ChaosMiddleware(RequestDelegate next, ChaosState estado, ILogger<ChaosMiddleware> logger)
{
    private static readonly string[] CaminhosProtegidos = ["/api/diagnostico"];

    /// <summary>Intercepta a requisição e aplica a falha simulada quando aplicável.</summary>
    /// <param name="context">Contexto HTTP da requisição.</param>
    public async Task InvokeAsync(HttpContext context)
    {
        var caminho = context.Request.Path.Value ?? string.Empty;

        if (!estado.Habilitado || CaminhosProtegidos.Any(p => caminho.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
        {
            await next(context);
            return;
        }

        logger.LogWarning("Falha simulada ativa ({Modo}) — rejeitando {Metodo} {Caminho}",
            estado.Modo, context.Request.Method, caminho);

        if (estado.Modo == ModoFalha.Lentidao)
        {
            try
            {
                await Task.Delay(estado.AtrasoMs, context.RequestAborted);
            }
            catch (OperationCanceledException)
            {
                // O chamador desistiu (timeout do Polly). Nada a responder.
                return;
            }
        }

        var problema = new ProblemDetails
        {
            Status = StatusCodes.Status503ServiceUnavailable,
            Title = "Serviço indisponível",
            Detail = "O serviço de Estoque está indisponível (falha simulada ativa)."
        };
        problema.Extensions["codigo"] = "ESTOQUE_INDISPONIVEL";
        problema.Extensions["falhaSimulada"] = true;
        problema.Extensions["traceId"] = context.TraceIdentifier;

        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        await context.Response.WriteAsJsonAsync(problema, context.RequestAborted);
    }
}
