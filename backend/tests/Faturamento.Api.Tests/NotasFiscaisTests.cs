using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Faturamento.Api.Contracts;
using Faturamento.Api.Domain;

namespace Faturamento.Api.Tests;

/// <summary>Testes de cadastro e numeração de notas fiscais.</summary>
public class NotasFiscaisTests(FaturamentoApiFactory fabrica) : IClassFixture<FaturamentoApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly FaturamentoApiFactory _fabrica = fabrica;
    private readonly HttpClient _cliente = fabrica.CreateClient();

    [Fact(DisplayName = "Nota criada nasce Aberta e recebe número sequencial")]
    public async Task CriarNota_DeveNascerAbertaComNumeroSequencial()
    {
        var produto = _fabrica.Estoque.AdicionarProduto("N-SEQ", 100);

        var primeira = await CriarNotaAsync(produto.Id, 1, "Cliente A");
        var segunda = await CriarNotaAsync(produto.Id, 1, "Cliente B");

        Assert.Equal(StatusNotaFiscal.Aberta, primeira.Status);
        Assert.Equal(StatusNotaFiscal.Aberta, segunda.Status);
        Assert.Equal(primeira.Numero + 1, segunda.Numero);
    }

    [Fact(DisplayName = "Notas criadas em paralelo recebem números distintos")]
    public async Task CriarNotas_EmParalelo_DevemTerNumerosDistintos()
    {
        var produto = _fabrica.Estoque.AdicionarProduto("N-PARALELO", 100);

        var criacoes = Enumerable.Range(0, 6).Select(indice =>
            CriarNotaAsync(produto.Id, 1, $"Paralelo {indice}", _fabrica.CreateClient()));

        var notas = await Task.WhenAll(criacoes);
        var numeros = notas.Select(n => n.Numero).ToList();

        Assert.Equal(numeros.Count, numeros.Distinct().Count());
    }

    [Fact(DisplayName = "Nota com produto inexistente no Estoque é recusada com 422")]
    public async Task CriarNota_ComProdutoInexistente_DeveRecusar()
    {
        var resposta = await _cliente.PostAsJsonAsync(
            "/api/notas",
            new SalvarNotaFiscalRequest("Cliente", [new SalvarItemNotaRequest(Guid.NewGuid(), 1)]));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        Assert.Equal("PRODUTO_NAO_ENCONTRADO", await LerCodigoDoErroAsync(resposta));
    }

    [Fact(DisplayName = "Nota sem itens é recusada com 400")]
    public async Task CriarNota_SemItens_DeveRecusar()
    {
        var resposta = await _cliente.PostAsJsonAsync(
            "/api/notas",
            new SalvarNotaFiscalRequest("Cliente", []));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact(DisplayName = "Linhas repetidas do mesmo produto são somadas em um único item")]
    public async Task CriarNota_ComProdutoRepetido_DeveSomarQuantidades()
    {
        var produto = _fabrica.Estoque.AdicionarProduto("N-REPETIDO", 100);

        var resposta = await _cliente.PostAsJsonAsync(
            "/api/notas",
            new SalvarNotaFiscalRequest(
                "Cliente",
                [new SalvarItemNotaRequest(produto.Id, 2), new SalvarItemNotaRequest(produto.Id, 3)]));

        resposta.EnsureSuccessStatusCode();
        var nota = await LerNotaAsync(resposta);

        Assert.Single(nota.Itens);
        Assert.Equal(5, nota.Itens[0].Quantidade);
        Assert.Equal(5, nota.QuantidadeTotal);
    }

    [Fact(DisplayName = "Nota aberta pode ser editada e excluída")]
    public async Task NotaAberta_PodeSerEditadaEExcluida()
    {
        var produto = _fabrica.Estoque.AdicionarProduto("N-EDITAR", 100);
        var nota = await CriarNotaAsync(produto.Id, 1, "Antes");

        var edicao = await _cliente.PutAsJsonAsync(
            $"/api/notas/{nota.Id}",
            new SalvarNotaFiscalRequest("Depois", [new SalvarItemNotaRequest(produto.Id, 4)]));

        edicao.EnsureSuccessStatusCode();
        var editada = await LerNotaAsync(edicao);
        Assert.Equal("Depois", editada.Cliente);
        Assert.Equal(4, editada.QuantidadeTotal);

        var exclusao = await _cliente.DeleteAsync($"/api/notas/{nota.Id}");
        Assert.Equal(HttpStatusCode.NoContent, exclusao.StatusCode);

        var consulta = await _cliente.GetAsync($"/api/notas/{nota.Id}");
        Assert.Equal(HttpStatusCode.NotFound, consulta.StatusCode);
    }

    /// <summary>Cria uma nota com um único item.</summary>
    private async Task<NotaFiscalDto> CriarNotaAsync(
        Guid produtoId,
        int quantidade,
        string cliente,
        HttpClient? clienteHttp = null)
    {
        var http = clienteHttp ?? _cliente;
        var resposta = await http.PostAsJsonAsync(
            "/api/notas",
            new SalvarNotaFiscalRequest(cliente, [new SalvarItemNotaRequest(produtoId, quantidade)]));

        resposta.EnsureSuccessStatusCode();
        return await LerNotaAsync(resposta);
    }

    /// <summary>Desserializa uma nota da resposta, tratando enums como texto.</summary>
    private static async Task<NotaFiscalDto> LerNotaAsync(HttpResponseMessage resposta) =>
        JsonSerializer.Deserialize<NotaFiscalDto>(await resposta.Content.ReadAsStringAsync(), Json)
        ?? throw new InvalidOperationException("A API não devolveu a nota.");

    /// <summary>Lê o campo <c>codigo</c> do ProblemDetails devolvido pela API.</summary>
    private static async Task<string?> LerCodigoDoErroAsync(HttpResponseMessage resposta)
    {
        using var documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return documento.RootElement.TryGetProperty("codigo", out var codigo) ? codigo.GetString() : null;
    }
}
