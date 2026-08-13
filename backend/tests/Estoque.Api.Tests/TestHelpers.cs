using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Estoque.Api.Contracts;

namespace Estoque.Api.Tests;

/// <summary>Utilitários compartilhados pelos testes de integração do Estoque.</summary>
internal static class TestHelpers
{
    /// <summary>Opções de JSON equivalentes às usadas pela API (enums como texto).</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Cadastra um produto e devolve o registro criado.</summary>
    /// <param name="cliente">Cliente HTTP apontando para a API.</param>
    /// <param name="codigo">Código do produto.</param>
    /// <param name="saldo">Saldo inicial.</param>
    public static async Task<ProdutoDto> CriarProdutoAsync(HttpClient cliente, string codigo, int saldo)
    {
        var resposta = await cliente.PostAsJsonAsync(
            "/api/produtos",
            new SalvarProdutoRequest(codigo, $"Produto {codigo}", saldo));

        resposta.EnsureSuccessStatusCode();

        return await resposta.Content.ReadFromJsonAsync<ProdutoDto>()
            ?? throw new InvalidOperationException("A API não devolveu o produto criado.");
    }

    /// <summary>Lê o campo <c>codigo</c> do ProblemDetails devolvido pela API.</summary>
    /// <param name="resposta">Resposta HTTP de erro.</param>
    public static async Task<string?> LerCodigoDoErroAsync(HttpResponseMessage resposta)
    {
        using var documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return documento.RootElement.TryGetProperty("codigo", out var codigo) ? codigo.GetString() : null;
    }

    /// <summary>Envia uma baixa de estoque com a chave de idempotência informada.</summary>
    /// <param name="cliente">Cliente HTTP apontando para a API.</param>
    /// <param name="chave">Valor do header <c>Idempotency-Key</c>; <c>null</c> omite o header.</param>
    /// <param name="requisicao">Corpo da requisição.</param>
    public static Task<HttpResponseMessage> BaixarAsync(
        HttpClient cliente,
        string? chave,
        BaixaEstoqueRequest requisicao)
    {
        var mensagem = new HttpRequestMessage(HttpMethod.Post, "/api/estoque/baixas")
        {
            Content = JsonContent.Create(requisicao),
        };

        if (chave is not null)
        {
            mensagem.Headers.Add("Idempotency-Key", chave);
        }

        return cliente.SendAsync(mensagem);
    }

    /// <summary>Lê um movimento de estoque da resposta.</summary>
    /// <param name="resposta">Resposta HTTP de sucesso.</param>
    public static async Task<MovimentoDto> LerMovimentoAsync(HttpResponseMessage resposta)
    {
        var conteudo = await resposta.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<MovimentoDto>(conteudo, Json)
            ?? throw new InvalidOperationException("A API não devolveu o movimento.");
    }
}
