using System.Net;
using System.Net.Http.Json;
using Estoque.Api.Contracts;

namespace Estoque.Api.Tests;

/// <summary>Testes do cadastro de produtos.</summary>
public class ProdutosEndpointsTests(EstoqueApiFactory fabrica) : IClassFixture<EstoqueApiFactory>
{
    private readonly HttpClient _cliente = fabrica.CreateClient();

    [Fact(DisplayName = "Cadastrar produto devolve 201 e o produto passa a aparecer na listagem")]
    public async Task CriarProduto_DeveCadastrarEListar()
    {
        var resposta = await _cliente.PostAsJsonAsync(
            "/api/produtos",
            new SalvarProdutoRequest("T-CRIAR", "Produto de teste", 15));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);

        var criado = await resposta.Content.ReadFromJsonAsync<ProdutoDto>();
        Assert.NotNull(criado);
        Assert.Equal("T-CRIAR", criado.Codigo);
        Assert.Equal(15, criado.Saldo);

        var pagina = await _cliente.GetFromJsonAsync<PaginaDto<ProdutoDto>>("/api/produtos?busca=T-CRIAR");
        Assert.NotNull(pagina);
        Assert.Contains(pagina.Itens, p => p.Id == criado.Id);
    }

    [Fact(DisplayName = "Cadastrar produto com código já existente devolve 409")]
    public async Task CriarProduto_ComCodigoDuplicado_DeveRecusar()
    {
        await _cliente.PostAsJsonAsync(
            "/api/produtos",
            new SalvarProdutoRequest("T-DUPLICADO", "Primeiro", 1));

        var resposta = await _cliente.PostAsJsonAsync(
            "/api/produtos",
            new SalvarProdutoRequest("T-DUPLICADO", "Segundo", 1));

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Equal("CODIGO_DUPLICADO", await TestHelpers.LerCodigoDoErroAsync(resposta));
    }

    [Theory(DisplayName = "Cadastrar produto com campo obrigatório inválido devolve 400")]
    [InlineData("", "Sem código", 1)]
    [InlineData("T-X", "", 1)]
    [InlineData("T-X", "Saldo negativo", -1)]
    public async Task CriarProduto_ComDadosInvalidos_DeveRecusar(string codigo, string descricao, int saldo)
    {
        var resposta = await _cliente.PostAsJsonAsync(
            "/api/produtos",
            new SalvarProdutoRequest(codigo, descricao, saldo));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact(DisplayName = "Buscar produto inexistente devolve 404 com código de erro estável")]
    public async Task ObterProduto_Inexistente_DeveDevolver404()
    {
        var resposta = await _cliente.GetAsync($"/api/produtos/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.Equal("PRODUTO_NAO_ENCONTRADO", await TestHelpers.LerCodigoDoErroAsync(resposta));
    }

    [Fact(DisplayName = "Consulta em lote devolve apenas os produtos existentes")]
    public async Task ObterEmLote_DeveIgnorarIdsInexistentes()
    {
        var criado = await TestHelpers.CriarProdutoAsync(_cliente, "T-LOTE", 5);
        var inexistente = Guid.NewGuid();

        var produtos = await _cliente.GetFromJsonAsync<List<ProdutoDto>>(
            $"/api/produtos/lote?ids={criado.Id}&ids={inexistente}");

        Assert.NotNull(produtos);
        Assert.Single(produtos);
        Assert.Equal(criado.Id, produtos[0].Id);
    }

    [Fact(DisplayName = "Excluir produto remove o registro do catálogo")]
    public async Task ExcluirProduto_DeveRemover()
    {
        var criado = await TestHelpers.CriarProdutoAsync(_cliente, "T-EXCLUIR", 3);

        var exclusao = await _cliente.DeleteAsync($"/api/produtos/{criado.Id}");
        Assert.Equal(HttpStatusCode.NoContent, exclusao.StatusCode);

        var consulta = await _cliente.GetAsync($"/api/produtos/{criado.Id}");
        Assert.Equal(HttpStatusCode.NotFound, consulta.StatusCode);
    }
}
