using Estoque.Api.Application;
using Estoque.Api.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace Estoque.Api.Endpoints;

/// <summary>Endpoints REST de movimentação de saldo consumidos pelo serviço de Faturamento.</summary>
public static class EstoqueEndpoints
{
    /// <summary>Nome do header que transporta a chave de idempotência.</summary>
    public const string HeaderIdempotencia = "Idempotency-Key";

    /// <summary>Registra as rotas de <c>/api/estoque</c>.</summary>
    /// <param name="app">Construtor de rotas da aplicação.</param>
    /// <returns>O próprio construtor, para encadeamento.</returns>
    public static IEndpointRouteBuilder MapEstoqueEndpoints(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/estoque").WithTags("Estoque");

        grupo.MapPost("/baixas", async (
            [FromHeader(Name = HeaderIdempotencia)] string? chaveIdempotencia,
            BaixaEstoqueRequest request,
            MovimentacaoEstoqueService servico,
            CancellationToken ct) =>
        {
            var erros = request.Validar();

            if (string.IsNullOrWhiteSpace(chaveIdempotencia))
            {
                erros.Adicionar(HeaderIdempotencia,
                    $"Informe o header '{HeaderIdempotencia}' para garantir que a baixa não seja aplicada duas vezes.");
            }
            else if (chaveIdempotencia.Trim().Length > 120)
            {
                erros.Adicionar(HeaderIdempotencia, "A chave de idempotência deve ter no máximo 120 caracteres.");
            }

            if (erros.Count > 0)
            {
                return Results.ValidationProblem(erros, title: "Requisição de baixa inválida");
            }

            var movimento = await servico.BaixarAsync(chaveIdempotencia!.Trim(), request, ct);
            return Results.Ok(movimento);
        })
        .WithName("BaixarEstoque")
        .WithSummary("Baixa o saldo de um conjunto de produtos de forma atômica e idempotente.");

        grupo.MapGet("/movimentos", async (
            string? referenciaExterna,
            int? pagina,
            int? tamanhoPagina,
            MovimentacaoEstoqueService servico,
            CancellationToken ct) =>
        {
            var resultado = await servico.ListarAsync(referenciaExterna, pagina, tamanhoPagina, ct);
            return Results.Ok(resultado);
        })
        .WithName("ListarMovimentos")
        .WithSummary("Lista o histórico de movimentações de estoque.");

        return app;
    }
}
