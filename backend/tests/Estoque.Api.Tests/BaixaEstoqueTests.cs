using System.Net;
using System.Net.Http.Json;
using Estoque.Api.Contracts;

namespace Estoque.Api.Tests;

/// <summary>
/// Testes da baixa de estoque — o ponto onde estão as três garantias do serviço:
/// atomicidade, idempotência e controle de concorrência.
/// </summary>
public class BaixaEstoqueTests(EstoqueApiFactory fabrica) : IClassFixture<EstoqueApiFactory>
{
    private readonly EstoqueApiFactory _fabrica = fabrica;
    private readonly HttpClient _cliente = fabrica.CreateClient();

    [Fact(DisplayName = "Baixa sem o header Idempotency-Key é recusada com 400")]
    public async Task Baixa_SemChaveIdempotencia_DeveRecusar()
    {
        var produto = await TestHelpers.CriarProdutoAsync(_cliente, "B-SEMCHAVE", 10);

        var resposta = await TestHelpers.BaixarAsync(
            _cliente,
            chave: null,
            new BaixaEstoqueRequest("Testes", "ref-1", [new ItemBaixaRequest(produto.Id, 1)]));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact(DisplayName = "Baixa reduz o saldo exatamente pela quantidade solicitada")]
    public async Task Baixa_DeveReduzirSaldo()
    {
        var produto = await TestHelpers.CriarProdutoAsync(_cliente, "B-REDUZ", 10);

        var resposta = await TestHelpers.BaixarAsync(
            _cliente,
            Guid.NewGuid().ToString(),
            new BaixaEstoqueRequest("Testes", "ref-2", [new ItemBaixaRequest(produto.Id, 2)]));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var movimento = await TestHelpers.LerMovimentoAsync(resposta);
        Assert.False(movimento.Reprocessado);
        Assert.Equal(10, movimento.Itens[0].SaldoAnterior);
        Assert.Equal(8, movimento.Itens[0].SaldoAtual);

        var atualizado = await _cliente.GetFromJsonAsync<ProdutoDto>($"/api/produtos/{produto.Id}");
        Assert.Equal(8, atualizado!.Saldo);
    }

    [Fact(DisplayName = "Baixa repetida com a mesma chave não debita o saldo de novo")]
    public async Task Baixa_RepetidaComMesmaChave_DeveSerIdempotente()
    {
        var produto = await TestHelpers.CriarProdutoAsync(_cliente, "B-IDEMPOTENTE", 10);
        var chave = Guid.NewGuid().ToString();
        var requisicao = new BaixaEstoqueRequest("Testes", "ref-3", [new ItemBaixaRequest(produto.Id, 3)]);

        var primeira = await TestHelpers.BaixarAsync(_cliente, chave, requisicao);
        var segunda = await TestHelpers.BaixarAsync(_cliente, chave, requisicao);
        var terceira = await TestHelpers.BaixarAsync(_cliente, chave, requisicao);

        var movimento1 = await TestHelpers.LerMovimentoAsync(primeira);
        var movimento2 = await TestHelpers.LerMovimentoAsync(segunda);
        var movimento3 = await TestHelpers.LerMovimentoAsync(terceira);

        Assert.False(movimento1.Reprocessado);
        Assert.True(movimento2.Reprocessado);
        Assert.True(movimento3.Reprocessado);

        // As repetições devolvem exatamente o mesmo movimento, não um novo.
        Assert.Equal(movimento1.MovimentoId, movimento2.MovimentoId);
        Assert.Equal(movimento1.MovimentoId, movimento3.MovimentoId);

        var atualizado = await _cliente.GetFromJsonAsync<ProdutoDto>($"/api/produtos/{produto.Id}");
        Assert.Equal(7, atualizado!.Saldo);
    }

    [Fact(DisplayName = "Baixa com saldo insuficiente é recusada e não altera o saldo")]
    public async Task Baixa_ComSaldoInsuficiente_DeveRecusar()
    {
        var produto = await TestHelpers.CriarProdutoAsync(_cliente, "B-SEMSALDO", 2);

        var resposta = await TestHelpers.BaixarAsync(
            _cliente,
            Guid.NewGuid().ToString(),
            new BaixaEstoqueRequest("Testes", "ref-4", [new ItemBaixaRequest(produto.Id, 5)]));

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Equal("SALDO_INSUFICIENTE", await TestHelpers.LerCodigoDoErroAsync(resposta));

        var inalterado = await _cliente.GetFromJsonAsync<ProdutoDto>($"/api/produtos/{produto.Id}");
        Assert.Equal(2, inalterado!.Saldo);
    }

    [Fact(DisplayName = "Baixa com vários itens é atômica: um item sem saldo cancela todos")]
    public async Task Baixa_ComUmItemSemSaldo_NaoDeveAplicarNenhum()
    {
        var comSaldo = await TestHelpers.CriarProdutoAsync(_cliente, "B-ATOMICO-OK", 10);
        var semSaldo = await TestHelpers.CriarProdutoAsync(_cliente, "B-ATOMICO-FALHA", 1);

        var resposta = await TestHelpers.BaixarAsync(
            _cliente,
            Guid.NewGuid().ToString(),
            new BaixaEstoqueRequest(
                "Testes",
                "ref-5",
                [new ItemBaixaRequest(comSaldo.Id, 1), new ItemBaixaRequest(semSaldo.Id, 5)]));

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);

        var primeiro = await _cliente.GetFromJsonAsync<ProdutoDto>($"/api/produtos/{comSaldo.Id}");
        Assert.Equal(10, primeiro!.Saldo);
    }

    [Fact(DisplayName = "Baixa de produto inexistente devolve 404")]
    public async Task Baixa_ComProdutoInexistente_DeveDevolver404()
    {
        var resposta = await TestHelpers.BaixarAsync(
            _cliente,
            Guid.NewGuid().ToString(),
            new BaixaEstoqueRequest("Testes", "ref-6", [new ItemBaixaRequest(Guid.NewGuid(), 1)]));

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.Equal("PRODUTO_NAO_ENCONTRADO", await TestHelpers.LerCodigoDoErroAsync(resposta));
    }

    [Fact(DisplayName = "Cinco baixas simultâneas de 1 unidade em um saldo 3 aplicam exatamente 3")]
    public async Task BaixasSimultaneas_DevemRespeitarOSaldo()
    {
        var produto = await TestHelpers.CriarProdutoAsync(_cliente, "B-CONCORRENTE", 3);

        // Cada requisição tem a sua própria chave: são cinco operações distintas
        // disputando o mesmo saldo, e não repetições da mesma operação.
        var chamadas = Enumerable.Range(0, 5).Select(_ =>
            TestHelpers.BaixarAsync(
                _fabrica.CreateClient(),
                Guid.NewGuid().ToString(),
                new BaixaEstoqueRequest("Testes", "ref-concorrencia", [new ItemBaixaRequest(produto.Id, 1)])));

        var respostas = await Task.WhenAll(chamadas);

        var sucessos = respostas.Count(r => r.StatusCode == HttpStatusCode.OK);
        var recusas = respostas.Count(r => r.StatusCode == HttpStatusCode.Conflict);

        Assert.Equal(3, sucessos);
        Assert.Equal(2, recusas);

        var final = await _cliente.GetFromJsonAsync<ProdutoDto>($"/api/produtos/{produto.Id}");
        Assert.Equal(0, final!.Saldo);
    }

    [Fact(DisplayName = "Requisições simultâneas com a MESMA chave aplicam a baixa uma única vez")]
    public async Task BaixasSimultaneas_ComMesmaChave_DevemAplicarUmaVez()
    {
        var produto = await TestHelpers.CriarProdutoAsync(_cliente, "B-CORRIDA-IDEMPOTENTE", 10);
        var chave = Guid.NewGuid().ToString();
        var requisicao = new BaixaEstoqueRequest("Testes", "ref-corrida", [new ItemBaixaRequest(produto.Id, 2)]);

        var respostas = await Task.WhenAll(
            Enumerable.Range(0, 4).Select(_ =>
                TestHelpers.BaixarAsync(_fabrica.CreateClient(), chave, requisicao)));

        Assert.All(respostas, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));

        var movimentos = await Task.WhenAll(respostas.Select(TestHelpers.LerMovimentoAsync));
        Assert.Single(movimentos.Select(m => m.MovimentoId).Distinct());

        var final = await _cliente.GetFromJsonAsync<ProdutoDto>($"/api/produtos/{produto.Id}");
        Assert.Equal(8, final!.Saldo);
    }
}
