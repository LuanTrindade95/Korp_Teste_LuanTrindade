using Faturamento.Api.Application;
using Faturamento.Api.Contracts;
using Faturamento.Api.Domain;

namespace Faturamento.Api.Endpoints;

/// <summary>Endpoints REST das notas fiscais.</summary>
public static class NotasEndpoints
{
    /// <summary>Registra as rotas de <c>/api/notas</c>.</summary>
    /// <param name="app">Construtor de rotas da aplicação.</param>
    /// <returns>O próprio construtor, para encadeamento.</returns>
    public static IEndpointRouteBuilder MapNotasEndpoints(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/notas").WithTags("Notas fiscais");

        grupo.MapGet("/", async (
            StatusNotaFiscal? status,
            string? busca,
            int? pagina,
            int? tamanhoPagina,
            NotaFiscalService servico,
            CancellationToken ct) =>
        {
            var resultado = await servico.ListarAsync(status, busca, pagina, tamanhoPagina, ct);
            return Results.Ok(resultado);
        })
        .WithName("ListarNotas")
        .WithSummary("Lista as notas fiscais, com filtro por status e por número/cliente.");

        grupo.MapGet("/{id:guid}", async (Guid id, NotaFiscalService servico, CancellationToken ct) =>
        {
            var nota = await servico.ObterAsync(id, ct);
            return nota is null ? NotaNaoEncontrada(id) : Results.Ok(nota);
        })
        .WithName("ObterNota")
        .WithSummary("Obtém uma nota fiscal pelo identificador.");

        grupo.MapPost("/", async (
            SalvarNotaFiscalRequest request,
            NotaFiscalService servico,
            CancellationToken ct) =>
        {
            var erros = request.Validar();
            if (erros.Count > 0)
            {
                return Results.ValidationProblem(erros, title: "Dados da nota inválidos");
            }

            var nota = await servico.CriarAsync(request, ct);
            return Results.Created($"/api/notas/{nota.Id}", nota);
        })
        .WithName("CriarNota")
        .WithSummary("Cria uma nota fiscal com numeração sequencial e status Aberta.");

        grupo.MapPut("/{id:guid}", async (
            Guid id,
            SalvarNotaFiscalRequest request,
            NotaFiscalService servico,
            CancellationToken ct) =>
        {
            var erros = request.Validar();
            if (erros.Count > 0)
            {
                return Results.ValidationProblem(erros, title: "Dados da nota inválidos");
            }

            var nota = await servico.AtualizarAsync(id, request, ct);
            return nota is null ? NotaNaoEncontrada(id) : Results.Ok(nota);
        })
        .WithName("AtualizarNota")
        .WithSummary("Atualiza uma nota fiscal que ainda está aberta.");

        grupo.MapDelete("/{id:guid}", async (Guid id, NotaFiscalService servico, CancellationToken ct) =>
        {
            var excluida = await servico.ExcluirAsync(id, ct);
            return excluida ? Results.NoContent() : NotaNaoEncontrada(id);
        })
        .WithName("ExcluirNota")
        .WithSummary("Exclui uma nota fiscal que ainda está aberta.");

        grupo.MapPost("/{id:guid}/imprimir", async (
            Guid id,
            ImpressaoService servico,
            CancellationToken ct) =>
        {
            var resultado = await servico.ImprimirAsync(id, ct);
            return resultado is null ? NotaNaoEncontrada(id) : Results.Ok(resultado);
        })
        .WithName("ImprimirNota")
        .WithSummary("Imprime a nota: baixa o saldo dos produtos no Estoque e fecha o documento.");

        return app;
    }

    /// <summary>Resposta padrão 404 para nota inexistente.</summary>
    private static IResult NotaNaoEncontrada(Guid id) => Results.Problem(
        title: "Nota fiscal não encontrada",
        detail: $"Nenhuma nota fiscal encontrada para o identificador '{id}'.",
        statusCode: StatusCodes.Status404NotFound,
        extensions: new Dictionary<string, object?> { ["codigo"] = "NOTA_NAO_ENCONTRADA" });
}
