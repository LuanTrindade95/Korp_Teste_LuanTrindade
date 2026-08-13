using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Faturamento.Api.Contracts;
using Faturamento.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace Faturamento.Api.Integracao;

/// <summary>
/// Cliente HTTP tipado do microsserviço de Estoque.
///
/// A política de resiliência (timeout por tentativa, retry com backoff e circuit breaker)
/// é aplicada no pipeline do <see cref="HttpClient"/>, registrado em <c>Program.cs</c>.
/// A responsabilidade desta classe é traduzir o resultado dessa chamada em duas situações
/// bem diferentes, que o resto do sistema trata de formas opostas:
/// <list type="bullet">
///   <item><description><see cref="EstoqueIndisponivelException"/> — falha de infraestrutura; a operação pode ser repetida depois.</description></item>
///   <item><description><see cref="EstoqueRecusouException"/> — regra de negócio do Estoque; repetir daria o mesmo resultado.</description></item>
/// </list>
/// </summary>
public sealed class EstoqueClient(HttpClient http, IHttpClientFactory fabrica, ILogger<EstoqueClient> logger)
{
    /// <summary>Nome do header de idempotência aceito pelo serviço de Estoque.</summary>
    private const string HeaderIdempotencia = "Idempotency-Key";

    /// <summary>Nome do cliente HTTP usado exclusivamente pelo health check.</summary>
    public const string ClienteHealthCheck = "estoque-health";

    /// <summary>Consulta vários produtos de uma vez.</summary>
    /// <param name="ids">Identificadores dos produtos.</param>
    /// <param name="ct">Token de cancelamento da requisição.</param>
    /// <returns>Os produtos encontrados no Estoque.</returns>
    /// <exception cref="EstoqueIndisponivelException">Quando o Estoque não pôde ser alcançado.</exception>
    public async Task<IReadOnlyList<ProdutoEstoqueDto>> ObterProdutosAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var query = string.Join("&", ids.Distinct().Select(id => $"ids={id:D}"));

        using var resposta = await ExecutarAsync(
            () => http.GetAsync($"/api/produtos/lote?{query}", ct),
            "consultar produtos",
            ct);

        await GarantirSucessoAsync(resposta, ct);

        return await resposta.Content.ReadFromJsonAsync<List<ProdutoEstoqueDto>>(ct) ?? [];
    }

    /// <summary>Baixa o saldo dos produtos informados.</summary>
    /// <param name="chaveIdempotencia">
    /// Chave estável da operação. Reenvios com a mesma chave não baixam o saldo de novo.
    /// </param>
    /// <param name="request">Itens a baixar.</param>
    /// <param name="ct">Token de cancelamento da requisição.</param>
    /// <returns>O movimento aplicado pelo Estoque.</returns>
    /// <exception cref="EstoqueIndisponivelException">Quando o Estoque não pôde ser alcançado.</exception>
    /// <exception cref="EstoqueRecusouException">Quando o Estoque recusou a baixa (ex.: saldo insuficiente).</exception>
    public async Task<MovimentoEstoqueDto> BaixarAsync(
        Guid chaveIdempotencia, BaixaEstoqueRequest request, CancellationToken ct)
    {
        using var resposta = await ExecutarAsync(
            () =>
            {
                var mensagem = new HttpRequestMessage(HttpMethod.Post, "/api/estoque/baixas")
                {
                    Content = JsonContent.Create(request)
                };
                mensagem.Headers.Add(HeaderIdempotencia, chaveIdempotencia.ToString("D"));
                return http.SendAsync(mensagem, ct);
            },
            "baixar estoque",
            ct);

        await GarantirSucessoAsync(resposta, ct);

        return await resposta.Content.ReadFromJsonAsync<MovimentoEstoqueDto>(ct)
            ?? throw new EstoqueIndisponivelException(
                "O serviço de Estoque respondeu com um corpo vazio na baixa de saldo.");
    }

    /// <summary>Verifica se o serviço de Estoque está respondendo.</summary>
    /// <param name="ct">Token de cancelamento da requisição.</param>
    /// <returns><c>true</c> quando o Estoque respondeu com sucesso.</returns>
    /// <remarks>
    /// Nunca lança: é usado pelo health check, onde "não respondeu" já é a resposta.
    /// Usa um cliente HTTP separado, sem a política de resiliência, para não alimentar o
    /// circuit breaker nem esperar retries apenas para pintar um indicador na tela.
    /// </remarks>
    public async Task<bool> EstaSaudavelAsync(CancellationToken ct)
    {
        try
        {
            using var origem = CancellationTokenSource.CreateLinkedTokenSource(ct);
            origem.CancelAfter(TimeSpan.FromSeconds(3));

            var cliente = fabrica.CreateClient(ClienteHealthCheck);
            using var resposta = await cliente.GetAsync("/health", origem.Token);
            return resposta.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogWarning("Health check do Estoque falhou: {Mensagem}", ex.Message);
            return false;
        }
    }

    /// <summary>
    /// Executa a chamada HTTP traduzindo qualquer falha de transporte, timeout ou circuito
    /// aberto em <see cref="EstoqueIndisponivelException"/> com uma mensagem exibível.
    /// </summary>
    private async Task<HttpResponseMessage> ExecutarAsync(
        Func<Task<HttpResponseMessage>> chamada, string operacao, CancellationToken ct)
    {
        try
        {
            return await chamada();
        }
        catch (BrokenCircuitException ex)
        {
            logger.LogError(ex, "Circuito aberto ao {Operacao} no serviço de Estoque", operacao);
            throw new EstoqueIndisponivelException(
                "O serviço de Estoque está fora do ar e as chamadas foram temporariamente suspensas " +
                "(circuito aberto). Aguarde alguns segundos e tente novamente.", ex);
        }
        catch (TimeoutRejectedException ex)
        {
            logger.LogError(ex, "Timeout ao {Operacao} no serviço de Estoque", operacao);
            throw new EstoqueIndisponivelException(
                "O serviço de Estoque não respondeu dentro do tempo limite. Tente novamente em instantes.", ex);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Tempo limite excedido ao {Operacao} no serviço de Estoque", operacao);
            throw new EstoqueIndisponivelException(
                "O serviço de Estoque não respondeu dentro do tempo limite. Tente novamente em instantes.", ex);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Falha de comunicação ao {Operacao} no serviço de Estoque", operacao);
            throw new EstoqueIndisponivelException(
                "Não foi possível se comunicar com o serviço de Estoque. Verifique se ele está no ar e tente novamente.", ex);
        }
    }

    /// <summary>
    /// Converte respostas de erro em exceções: 5xx vira indisponibilidade, 4xx vira recusa
    /// de negócio (com o código e os detalhes que o Estoque devolveu no ProblemDetails).
    /// </summary>
    private async Task GarantirSucessoAsync(HttpResponseMessage resposta, CancellationToken ct)
    {
        if (resposta.IsSuccessStatusCode)
        {
            return;
        }

        var status = (int)resposta.StatusCode;
        var problema = await LerProblemaAsync(resposta, ct);

        if (status >= 500 || resposta.StatusCode == HttpStatusCode.RequestTimeout)
        {
            logger.LogError("Serviço de Estoque respondeu {Status}: {Detalhe}", status, problema.Detalhe);
            throw new EstoqueIndisponivelException(
                problema.Codigo == "ESTOQUE_INDISPONIVEL" && !string.IsNullOrWhiteSpace(problema.Detalhe)
                    ? problema.Detalhe
                    : "O serviço de Estoque está indisponível no momento. A operação não foi concluída.");
        }

        logger.LogWarning("Serviço de Estoque recusou a operação ({Status}/{Codigo}): {Detalhe}",
            status, problema.Codigo, problema.Detalhe);

        throw new EstoqueRecusouException(problema.Codigo, problema.Detalhe, status, problema.Extras);
    }

    /// <summary>Lê o ProblemDetails da resposta, com defaults quando o corpo não é legível.</summary>
    private async Task<(string Codigo, string Detalhe, IReadOnlyDictionary<string, object?> Extras)> LerProblemaAsync(
        HttpResponseMessage resposta, CancellationToken ct)
    {
        try
        {
            var problema = await resposta.Content.ReadFromJsonAsync<ProblemDetails>(ct);
            if (problema is null)
            {
                return ("ESTOQUE_ERRO", "O serviço de Estoque recusou a operação.", new Dictionary<string, object?>());
            }

            var codigo = problema.Extensions.TryGetValue("codigo", out var valor) && valor is JsonElement { ValueKind: JsonValueKind.String } elemento
                ? elemento.GetString() ?? "ESTOQUE_ERRO"
                : "ESTOQUE_ERRO";

            var detalhe = string.IsNullOrWhiteSpace(problema.Detail)
                ? problema.Title ?? "O serviço de Estoque recusou a operação."
                : problema.Detail;

            // Repassa apenas os dados úteis ao usuário; traceId/codigo do Estoque ficam nos logs.
            var extras = problema.Extensions
                .Where(par => par.Key is "itens" or "produtosNaoEncontrados")
                .ToDictionary(par => par.Key, par => par.Value);

            return (codigo, detalhe, extras);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            logger.LogWarning(ex, "Não foi possível interpretar o erro devolvido pelo Estoque");
            return ("ESTOQUE_ERRO", "O serviço de Estoque recusou a operação.", new Dictionary<string, object?>());
        }
    }
}
