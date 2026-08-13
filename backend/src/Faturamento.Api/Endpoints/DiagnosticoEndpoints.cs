using Faturamento.Api.Integracao;

namespace Faturamento.Api.Endpoints;

/// <summary>
/// Endpoints de diagnóstico do Faturamento. A tela de Diagnóstico do front-end usa estas
/// rotas para mostrar, lado a lado, a saúde do próprio serviço e a do Estoque — que é a
/// forma mais direta de enxergar a falha simulada acontecendo.
/// </summary>
public static class DiagnosticoEndpoints
{
    /// <summary>Registra as rotas de diagnóstico e health check.</summary>
    /// <param name="app">Construtor de rotas da aplicação.</param>
    /// <returns>O próprio construtor, para encadeamento.</returns>
    public static IEndpointRouteBuilder MapDiagnosticoEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/health", () => Results.Ok(new
        {
            servico = "Faturamento",
            status = "Saudavel",
            verificadoEm = DateTime.UtcNow
        }))
        .WithTags("Diagnóstico")
        .WithSummary("Verifica se o serviço de Faturamento está no ar.");

        app.MapGet("/api/diagnostico/dependencias", async (EstoqueClient estoque, CancellationToken ct) =>
        {
            var estoqueSaudavel = await estoque.EstaSaudavelAsync(ct);

            return Results.Ok(new
            {
                servico = "Faturamento",
                status = "Saudavel",
                dependencias = new[]
                {
                    new
                    {
                        nome = "Estoque",
                        status = estoqueSaudavel ? "Saudavel" : "Indisponivel",
                        impacto = estoqueSaudavel
                            ? "Nenhum."
                            : "A criação e a impressão de notas ficam indisponíveis até o Estoque voltar."
                    }
                },
                verificadoEm = DateTime.UtcNow
            });
        })
        .WithTags("Diagnóstico")
        .WithSummary("Informa o estado do Faturamento e da sua dependência no serviço de Estoque.");

        return app;
    }
}
