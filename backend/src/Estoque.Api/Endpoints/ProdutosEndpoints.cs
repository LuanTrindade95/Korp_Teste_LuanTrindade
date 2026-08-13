using Estoque.Api.Application;
using Estoque.Api.Contracts;

namespace Estoque.Api.Endpoints;

/// <summary>Endpoints REST do cadastro de produtos.</summary>
public static class ProdutosEndpoints
{
    /// <summary>Registra as rotas de <c>/api/produtos</c>.</summary>
    /// <param name="app">Construtor de rotas da aplicação.</param>
    /// <returns>O próprio construtor, para encadeamento.</returns>
    public static IEndpointRouteBuilder MapProdutosEndpoints(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/produtos").WithTags("Produtos");

        grupo.MapGet("/", async (
            string? busca,
            int? pagina,
            int? tamanhoPagina,
            ProdutoService servico,
            CancellationToken ct) =>
        {
            var resultado = await servico.ListarAsync(busca, pagina, tamanhoPagina, ct);
            return Results.Ok(resultado);
        })
        .WithName("ListarProdutos")
        .WithSummary("Lista os produtos cadastrados, com filtro por código/descrição e paginação.");

        grupo.MapGet("/lote", async (Guid[] ids, ProdutoService servico, CancellationToken ct) =>
        {
            var produtos = await servico.ObterPorIdsAsync(ids, ct);
            return Results.Ok(produtos);
        })
        .WithName("ObterProdutosEmLote")
        .WithSummary("Obtém vários produtos de uma vez (evita N+1 na validação de itens da nota).");

        grupo.MapGet("/{id:guid}", async (Guid id, ProdutoService servico, CancellationToken ct) =>
        {
            var produto = await servico.ObterAsync(id, ct);
            return produto is null ? ProdutoNaoEncontrado(id) : Results.Ok(produto);
        })
        .WithName("ObterProduto")
        .WithSummary("Obtém um produto pelo identificador.");

        grupo.MapPost("/", async (
            SalvarProdutoRequest request,
            ProdutoService servico,
            CancellationToken ct) =>
        {
            var erros = request.Validar();
            if (erros.Count > 0)
            {
                return Results.ValidationProblem(erros, title: "Dados do produto inválidos");
            }

            var produto = await servico.CriarAsync(request, ct);
            return Results.Created($"/api/produtos/{produto.Id}", produto);
        })
        .WithName("CriarProduto")
        .WithSummary("Cadastra um novo produto.");

        grupo.MapPut("/{id:guid}", async (
            Guid id,
            SalvarProdutoRequest request,
            ProdutoService servico,
            CancellationToken ct) =>
        {
            var erros = request.Validar();
            if (erros.Count > 0)
            {
                return Results.ValidationProblem(erros, title: "Dados do produto inválidos");
            }

            var produto = await servico.AtualizarAsync(id, request, ct);
            return produto is null ? ProdutoNaoEncontrado(id) : Results.Ok(produto);
        })
        .WithName("AtualizarProduto")
        .WithSummary("Atualiza um produto existente.");

        grupo.MapDelete("/{id:guid}", async (Guid id, ProdutoService servico, CancellationToken ct) =>
        {
            var excluido = await servico.ExcluirAsync(id, ct);
            return excluido ? Results.NoContent() : ProdutoNaoEncontrado(id);
        })
        .WithName("ExcluirProduto")
        .WithSummary("Exclui um produto.");

        return app;
    }

    /// <summary>Resposta padrão 404 para produto inexistente.</summary>
    private static IResult ProdutoNaoEncontrado(Guid id) => Results.Problem(
        title: "Produto não encontrado",
        detail: $"Nenhum produto encontrado para o identificador '{id}'.",
        statusCode: StatusCodes.Status404NotFound,
        extensions: new Dictionary<string, object?> { ["codigo"] = "PRODUTO_NAO_ENCONTRADO" });
}
