using Estoque.Api.Contracts;
using Estoque.Api.Infrastructure;

namespace Estoque.Api.Endpoints;

/// <summary>
/// Endpoints de diagnóstico. Ficam fora do alcance da falha simulada de propósito: é por
/// aqui que a simulação é ligada e — principalmente — desligada.
/// </summary>
public static class DiagnosticoEndpoints
{
    /// <summary>Registra as rotas de <c>/api/diagnostico</c>.</summary>
    /// <param name="app">Construtor de rotas da aplicação.</param>
    /// <returns>O próprio construtor, para encadeamento.</returns>
    public static IEndpointRouteBuilder MapDiagnosticoEndpoints(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/diagnostico").WithTags("Diagnóstico");

        grupo.MapGet("/falha-simulada", (ChaosState estado) => Results.Ok(MapearEstado(estado)))
            .WithName("ObterFalhaSimulada")
            .WithSummary("Consulta o estado da simulação de falha do serviço de Estoque.");

        grupo.MapPost("/falha-simulada", (
            ChaosRequest request,
            ChaosState estado,
            ILogger<ChaosState> logger) =>
        {
            var modo = request.Modo switch
            {
                ModoFalhaDto.Lentidao => ModoFalha.Lentidao,
                _ => ModoFalha.Erro
            };

            estado.Configurar(request.Habilitado, modo, request.AtrasoMs);

            logger.LogWarning("Simulação de falha do Estoque {Estado} (modo {Modo})",
                request.Habilitado ? "LIGADA" : "DESLIGADA", modo);

            return Results.Ok(MapearEstado(estado));
        })
        .WithName("ConfigurarFalhaSimulada")
        .WithSummary("Liga ou desliga a simulação de falha usada para demonstrar a resiliência do sistema.");

        return app;
    }

    /// <summary>Converte o estado interno da simulação em DTO de resposta.</summary>
    private static ChaosDto MapearEstado(ChaosState estado) => new(
        estado.Habilitado,
        estado.Modo == ModoFalha.Lentidao ? ModoFalhaDto.Lentidao : ModoFalhaDto.Erro,
        estado.AtrasoMs);
}
