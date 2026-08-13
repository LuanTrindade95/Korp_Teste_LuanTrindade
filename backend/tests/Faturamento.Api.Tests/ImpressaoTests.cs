using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Faturamento.Api.Contracts;
using Faturamento.Api.Domain;

namespace Faturamento.Api.Tests;

/// <summary>
/// Testes da impressão de notas — a operação que atravessa os dois microsserviços.
///
/// Cada teste usa a sua própria instância da API (e do Estoque simulado) porque o modo
/// de falha é estado global do simulador: compartilhá-lo entre testes tornaria os
/// resultados dependentes da ordem de execução.
/// </summary>
public class ImpressaoTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact(DisplayName = "Impressão fecha a nota e baixa o saldo no Estoque")]
    public async Task Imprimir_DeveFecharNotaEBaixarEstoque()
    {
        using var fabrica = new FaturamentoApiFactory();
        var cliente = fabrica.CreateClient();
        var produto = fabrica.Estoque.AdicionarProduto("I-OK", 10);
        var nota = await CriarNotaAsync(cliente, produto.Id, 2);

        var resposta = await cliente.PostAsync($"/api/notas/{nota.Id}/imprimir", null);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var resultado = await LerAsync<ResultadoImpressaoDto>(resposta);
        Assert.Equal(StatusNotaFiscal.Fechada, resultado.Nota.Status);
        Assert.NotNull(resultado.Nota.ImpressaEm);
        Assert.False(resultado.EstoqueJaHaviaSidoBaixado);
        Assert.Equal(10, resultado.Movimento.Itens[0].SaldoAnterior);
        Assert.Equal(8, resultado.Movimento.Itens[0].SaldoAtual);
        Assert.Equal(8, fabrica.Estoque.Produtos[produto.Id].Saldo);
    }

    [Fact(DisplayName = "Nota já fechada não pode ser impressa de novo")]
    public async Task Imprimir_NotaJaFechada_DeveRecusar()
    {
        using var fabrica = new FaturamentoApiFactory();
        var cliente = fabrica.CreateClient();
        var produto = fabrica.Estoque.AdicionarProduto("I-REIMPRESSAO", 10);
        var nota = await CriarNotaAsync(cliente, produto.Id, 1);

        await cliente.PostAsync($"/api/notas/{nota.Id}/imprimir", null);
        var segunda = await cliente.PostAsync($"/api/notas/{nota.Id}/imprimir", null);

        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
        Assert.Equal("NOTA_NAO_ESTA_ABERTA", await LerCodigoDoErroAsync(segunda));

        // O saldo foi baixado uma única vez.
        Assert.Equal(9, fabrica.Estoque.Produtos[produto.Id].Saldo);
    }

    [Fact(DisplayName = "Sem saldo, a impressão é recusada e a nota continua Aberta")]
    public async Task Imprimir_ComSaldoInsuficiente_DeveManterNotaAberta()
    {
        using var fabrica = new FaturamentoApiFactory();
        var cliente = fabrica.CreateClient();
        var produto = fabrica.Estoque.AdicionarProduto("I-SEMSALDO", 1);
        var nota = await CriarNotaAsync(cliente, produto.Id, 5);

        fabrica.Estoque.Modo = ModoEstoque.SaldoInsuficiente;

        var resposta = await cliente.PostAsync($"/api/notas/{nota.Id}/imprimir", null);

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Equal("SALDO_INSUFICIENTE", await LerCodigoDoErroAsync(resposta));

        var atual = await LerAsync<NotaFiscalDto>(await cliente.GetAsync($"/api/notas/{nota.Id}"));
        Assert.Equal(StatusNotaFiscal.Aberta, atual.Status);
        Assert.Null(atual.ImpressaEm);

        // Regra de negócio não é falha transitória: não pode haver retry.
        Assert.Equal(1, fabrica.Estoque.ChamadasDeBaixa);
    }

    [Fact(DisplayName = "Com o Estoque fora do ar, a impressão devolve 503, tenta novamente e mantém a nota Aberta")]
    public async Task Imprimir_ComEstoqueIndisponivel_DeveTentarNovamenteEManterNotaAberta()
    {
        using var fabrica = new FaturamentoApiFactory();
        var cliente = fabrica.CreateClient();
        var produto = fabrica.Estoque.AdicionarProduto("I-INDISPONIVEL", 10);
        var nota = await CriarNotaAsync(cliente, produto.Id, 1);

        fabrica.Estoque.Modo = ModoEstoque.Indisponivel;

        var resposta = await cliente.PostAsync($"/api/notas/{nota.Id}/imprimir", null);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
        Assert.Equal("ESTOQUE_INDISPONIVEL", await LerCodigoDoErroAsync(resposta));

        // A política de resiliência realmente tentou de novo antes de desistir.
        Assert.True(
            fabrica.Estoque.ChamadasDeBaixa > 1,
            $"Esperado mais de uma tentativa, houve {fabrica.Estoque.ChamadasDeBaixa}.");

        var atual = await LerAsync<NotaFiscalDto>(await cliente.GetAsync($"/api/notas/{nota.Id}"));
        Assert.Equal(StatusNotaFiscal.Aberta, atual.Status);
        Assert.Equal(10, fabrica.Estoque.Produtos[produto.Id].Saldo);
    }

    [Fact(DisplayName = "Depois de o Estoque voltar, a mesma nota imprime normalmente")]
    public async Task Imprimir_DepoisDeEstoqueVoltar_DeveFuncionar()
    {
        using var fabrica = new FaturamentoApiFactory();
        var cliente = fabrica.CreateClient();
        var produto = fabrica.Estoque.AdicionarProduto("I-RECUPERACAO", 10);
        var nota = await CriarNotaAsync(cliente, produto.Id, 3);

        fabrica.Estoque.Modo = ModoEstoque.Indisponivel;
        var falha = await cliente.PostAsync($"/api/notas/{nota.Id}/imprimir", null);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, falha.StatusCode);

        fabrica.Estoque.Modo = ModoEstoque.Sucesso;
        var sucesso = await cliente.PostAsync($"/api/notas/{nota.Id}/imprimir", null);

        Assert.Equal(HttpStatusCode.OK, sucesso.StatusCode);

        var resultado = await LerAsync<ResultadoImpressaoDto>(sucesso);
        Assert.Equal(StatusNotaFiscal.Fechada, resultado.Nota.Status);
        Assert.Equal(7, fabrica.Estoque.Produtos[produto.Id].Saldo);
    }

    [Fact(DisplayName = "Todas as tentativas de impressão de uma nota usam a mesma chave de idempotência")]
    public async Task Imprimir_DeveUsarSempreAMesmaChaveDeIdempotencia()
    {
        using var fabrica = new FaturamentoApiFactory();
        var cliente = fabrica.CreateClient();
        var produto = fabrica.Estoque.AdicionarProduto("I-CHAVE", 10);
        var nota = await CriarNotaAsync(cliente, produto.Id, 1);

        fabrica.Estoque.Modo = ModoEstoque.Indisponivel;
        await cliente.PostAsync($"/api/notas/{nota.Id}/imprimir", null);

        fabrica.Estoque.Modo = ModoEstoque.Sucesso;
        await cliente.PostAsync($"/api/notas/{nota.Id}/imprimir", null);

        var chaves = fabrica.Estoque.ChavesRecebidas.Distinct().ToList();

        // É isso que impede a baixa dupla: retry do Polly, novo clique do usuário ou
        // reprocessamento chegam ao Estoque sempre com a mesma chave.
        Assert.Single(chaves);
        Assert.NotEmpty(chaves[0]);
    }

    [Fact(DisplayName = "Nota fechada não pode mais ser editada nem excluída")]
    public async Task NotaFechada_NaoPodeSerAlterada()
    {
        using var fabrica = new FaturamentoApiFactory();
        var cliente = fabrica.CreateClient();
        var produto = fabrica.Estoque.AdicionarProduto("I-IMUTAVEL", 10);
        var nota = await CriarNotaAsync(cliente, produto.Id, 1);

        await cliente.PostAsync($"/api/notas/{nota.Id}/imprimir", null);

        var edicao = await cliente.PutAsJsonAsync(
            $"/api/notas/{nota.Id}",
            new SalvarNotaFiscalRequest("Outro", [new SalvarItemNotaRequest(produto.Id, 2)]));
        Assert.Equal(HttpStatusCode.Conflict, edicao.StatusCode);

        var exclusao = await cliente.DeleteAsync($"/api/notas/{nota.Id}");
        Assert.Equal(HttpStatusCode.Conflict, exclusao.StatusCode);
    }

    [Fact(DisplayName = "Imprimir nota inexistente devolve 404")]
    public async Task Imprimir_NotaInexistente_DeveDevolver404()
    {
        using var fabrica = new FaturamentoApiFactory();
        var cliente = fabrica.CreateClient();

        var resposta = await cliente.PostAsync($"/api/notas/{Guid.NewGuid()}/imprimir", null);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.Equal("NOTA_NAO_ENCONTRADA", await LerCodigoDoErroAsync(resposta));
    }

    /// <summary>Cria uma nota com um único item.</summary>
    private static async Task<NotaFiscalDto> CriarNotaAsync(HttpClient cliente, Guid produtoId, int quantidade)
    {
        var resposta = await cliente.PostAsJsonAsync(
            "/api/notas",
            new SalvarNotaFiscalRequest("Cliente de teste", [new SalvarItemNotaRequest(produtoId, quantidade)]));

        resposta.EnsureSuccessStatusCode();
        return await LerAsync<NotaFiscalDto>(resposta);
    }

    /// <summary>Desserializa o corpo da resposta tratando enums como texto.</summary>
    private static async Task<T> LerAsync<T>(HttpResponseMessage resposta) =>
        JsonSerializer.Deserialize<T>(await resposta.Content.ReadAsStringAsync(), Json)
        ?? throw new InvalidOperationException($"A API não devolveu um {typeof(T).Name}.");

    /// <summary>Lê o campo <c>codigo</c> do ProblemDetails devolvido pela API.</summary>
    private static async Task<string?> LerCodigoDoErroAsync(HttpResponseMessage resposta)
    {
        using var documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return documento.RootElement.TryGetProperty("codigo", out var codigo) ? codigo.GetString() : null;
    }
}
