using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Faturamento.Api.Contracts;

namespace Faturamento.Api.Tests;

/// <summary>Comportamento que o Estoque simulado deve apresentar na próxima baixa.</summary>
public enum ModoEstoque
{
    /// <summary>Aplica a baixa normalmente.</summary>
    Sucesso,

    /// <summary>Recusa por saldo insuficiente (regra de negócio, 409).</summary>
    SaldoInsuficiente,

    /// <summary>Responde 503, como se o serviço estivesse fora do ar.</summary>
    Indisponivel,
}

/// <summary>
/// Estoque simulado no lugar do serviço real.
///
/// Substituir o serviço aqui é o que permite testar o Faturamento de forma determinística:
/// dá para provocar saldo insuficiente e indisponibilidade sob demanda, e ainda contar
/// quantas vezes a política de resiliência realmente tentou.
/// </summary>
public sealed class EstoqueStubHandler : HttpMessageHandler
{
    private readonly ConcurrentDictionary<string, MovimentoEstoqueDto> _movimentosPorChave = new();

    /// <summary>Catálogo conhecido pelo Estoque simulado.</summary>
    public ConcurrentDictionary<Guid, ProdutoEstoqueDto> Produtos { get; } = new();

    /// <summary>Comportamento aplicado às chamadas de baixa.</summary>
    public ModoEstoque Modo { get; set; } = ModoEstoque.Sucesso;

    /// <summary>Quantidade de chamadas de baixa recebidas (conta as tentativas do retry).</summary>
    public int ChamadasDeBaixa;

    /// <summary>Chaves de idempotência recebidas, na ordem em que chegaram.</summary>
    public ConcurrentQueue<string> ChavesRecebidas { get; } = new();

    /// <summary>Cadastra um produto no catálogo simulado.</summary>
    /// <param name="codigo">Código do produto.</param>
    /// <param name="saldo">Saldo disponível.</param>
    /// <returns>O produto criado.</returns>
    public ProdutoEstoqueDto AdicionarProduto(string codigo, int saldo)
    {
        var produto = new ProdutoEstoqueDto(Guid.NewGuid(), codigo, $"Produto {codigo}", saldo);
        Produtos[produto.Id] = produto;
        return produto;
    }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var caminho = request.RequestUri!.AbsolutePath;

        if (caminho == "/health")
        {
            return Modo == ModoEstoque.Indisponivel
                ? Problema(HttpStatusCode.ServiceUnavailable, "Serviço indisponível", "ESTOQUE_INDISPONIVEL")
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { status = "Saudavel" }) };
        }

        if (caminho == "/api/produtos/lote")
        {
            var encontrados = request.RequestUri.Query
                .TrimStart('?')
                .Split('&', StringSplitOptions.RemoveEmptyEntries)
                .Where(parametro => parametro.StartsWith("ids=", StringComparison.Ordinal))
                .Select(parametro => Guid.TryParse(parametro[4..], out var guid) ? guid : Guid.Empty)
                .Where(guid => Produtos.ContainsKey(guid))
                .Select(guid => Produtos[guid])
                .ToList();

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(encontrados) };
        }

        if (caminho == "/api/estoque/baixas")
        {
            return await ResponderBaixaAsync(request, cancellationToken);
        }

        return new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    /// <summary>Monta a resposta da baixa conforme o modo configurado.</summary>
    private async Task<HttpResponseMessage> ResponderBaixaAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref ChamadasDeBaixa);

        var chave = request.Headers.TryGetValues("Idempotency-Key", out var valores)
            ? valores.First()
            : string.Empty;
        ChavesRecebidas.Enqueue(chave);

        if (Modo == ModoEstoque.Indisponivel)
        {
            return Problema(
                HttpStatusCode.ServiceUnavailable,
                "O serviço de Estoque está indisponível (simulado).",
                "ESTOQUE_INDISPONIVEL");
        }

        var corpo = await request.Content!.ReadFromJsonAsync<BaixaEstoqueRequest>(cancellationToken);

        if (Modo == ModoEstoque.SaldoInsuficiente)
        {
            var itens = corpo!.Itens
                .Select(item => new
                {
                    produtoId = item.ProdutoId,
                    codigo = Produtos.TryGetValue(item.ProdutoId, out var p) ? p.Codigo : "?",
                    descricao = Produtos.TryGetValue(item.ProdutoId, out var d) ? d.Descricao : "?",
                    saldoDisponivel = 0,
                    quantidadeSolicitada = item.Quantidade,
                })
                .ToArray();

            return Problema(
                HttpStatusCode.Conflict,
                "Saldo insuficiente em estoque para um ou mais produtos.",
                "SALDO_INSUFICIENTE",
                new Dictionary<string, object?> { ["itens"] = itens });
        }

        // Idempotência do próprio simulador: a mesma chave devolve o movimento original.
        if (_movimentosPorChave.TryGetValue(chave, out var existente))
        {
            var repetido = existente with { Reprocessado = true };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(repetido) };
        }

        var aplicados = new List<ItemMovimentoEstoqueDto>();

        foreach (var item in corpo!.Itens)
        {
            var produto = Produtos[item.ProdutoId];
            var novoSaldo = produto.Saldo - item.Quantidade;
            Produtos[item.ProdutoId] = produto with { Saldo = novoSaldo };

            aplicados.Add(new ItemMovimentoEstoqueDto(
                produto.Id,
                produto.Codigo,
                produto.Descricao,
                item.Quantidade,
                produto.Saldo,
                novoSaldo));
        }

        var movimento = new MovimentoEstoqueDto(
            Guid.NewGuid(),
            chave,
            DateTime.UtcNow,
            Reprocessado: false,
            aplicados);

        _movimentosPorChave[chave] = movimento;

        return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(movimento) };
    }

    /// <summary>Monta uma resposta de erro no formato ProblemDetails.</summary>
    private static HttpResponseMessage Problema(
        HttpStatusCode status,
        string detalhe,
        string codigo,
        IDictionary<string, object?>? extras = null)
    {
        var corpo = new Dictionary<string, object?>
        {
            ["title"] = "Erro no serviço de Estoque",
            ["status"] = (int)status,
            ["detail"] = detalhe,
            ["codigo"] = codigo,
        };

        if (extras is not null)
        {
            foreach (var (chave, valor) in extras)
            {
                corpo[chave] = valor;
            }
        }

        return new HttpResponseMessage(status)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(corpo),
                System.Text.Encoding.UTF8,
                "application/problem+json"),
        };
    }
}
