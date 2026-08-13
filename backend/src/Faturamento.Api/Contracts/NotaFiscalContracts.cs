using Faturamento.Api.Domain;

namespace Faturamento.Api.Contracts;

/// <summary>Item de uma nota fiscal, como exposto pela API.</summary>
/// <param name="Id">Identificador do item.</param>
/// <param name="ProdutoId">Produto no serviço de Estoque.</param>
/// <param name="ProdutoCodigo">Código do produto.</param>
/// <param name="ProdutoDescricao">Descrição do produto.</param>
/// <param name="Quantidade">Quantidade na nota.</param>
public record ItemNotaFiscalDto(
    Guid Id,
    Guid ProdutoId,
    string ProdutoCodigo,
    string ProdutoDescricao,
    int Quantidade);

/// <summary>Nota fiscal, como exposta pela API.</summary>
/// <param name="Id">Identificador da nota.</param>
/// <param name="Numero">Numeração sequencial.</param>
/// <param name="Status">Situação atual.</param>
/// <param name="Cliente">Nome do cliente (opcional).</param>
/// <param name="CriadaEm">Data/hora (UTC) de criação.</param>
/// <param name="ImpressaEm">Data/hora (UTC) da impressão, quando houver.</param>
/// <param name="QuantidadeTotal">Soma das quantidades de todos os itens.</param>
/// <param name="Itens">Itens da nota.</param>
public record NotaFiscalDto(
    Guid Id,
    int Numero,
    StatusNotaFiscal Status,
    string? Cliente,
    DateTime CriadaEm,
    DateTime? ImpressaEm,
    int QuantidadeTotal,
    IReadOnlyList<ItemNotaFiscalDto> Itens);

/// <summary>Item informado na criação/edição de uma nota.</summary>
/// <param name="ProdutoId">Produto no serviço de Estoque.</param>
/// <param name="Quantidade">Quantidade desejada.</param>
public record SalvarItemNotaRequest(Guid ProdutoId, int Quantidade);

/// <summary>Dados de entrada para criar ou editar uma nota fiscal.</summary>
/// <param name="Cliente">Nome do cliente (opcional).</param>
/// <param name="Itens">Itens da nota (ao menos um).</param>
public record SalvarNotaFiscalRequest(string? Cliente, List<SalvarItemNotaRequest>? Itens)
{
    /// <summary>Valida os campos da nota.</summary>
    /// <returns>Dicionário de erros por campo; vazio quando a entrada é válida.</returns>
    public Dictionary<string, string[]> Validar()
    {
        var erros = new Dictionary<string, string[]>();

        if (Cliente is { Length: > 160 })
        {
            erros.Adicionar("cliente", "O nome do cliente deve ter no máximo 160 caracteres.");
        }

        if (Itens is null || Itens.Count == 0)
        {
            erros.Adicionar("itens", "Inclua ao menos um produto na nota.");
            return erros;
        }

        if (Itens.Count > 100)
        {
            erros.Adicionar("itens", "A nota pode ter no máximo 100 itens.");
        }

        for (var i = 0; i < Itens.Count; i++)
        {
            var item = Itens[i];

            if (item.ProdutoId == Guid.Empty)
            {
                erros.Adicionar($"itens[{i}].produtoId", "Selecione o produto.");
            }

            if (item.Quantidade <= 0)
            {
                erros.Adicionar($"itens[{i}].quantidade", "A quantidade deve ser maior que zero.");
            }
            else if (item.Quantidade > 1_000_000)
            {
                erros.Adicionar($"itens[{i}].quantidade", "A quantidade deve ser no máximo 1.000.000.");
            }
        }

        return erros;
    }
}

/// <summary>Resultado da impressão de uma nota fiscal.</summary>
/// <param name="Nota">A nota já com status <c>Fechada</c>.</param>
/// <param name="Movimento">O movimento de estoque aplicado, com os saldos antes e depois.</param>
/// <param name="EstoqueJaHaviaSidoBaixado">
/// <c>true</c> quando o Estoque reconheceu a impressão como repetida — ou seja, o saldo já
/// tinha sido baixado numa tentativa anterior e não foi debitado de novo.
/// </param>
public record ResultadoImpressaoDto(
    NotaFiscalDto Nota,
    MovimentoEstoqueDto Movimento,
    bool EstoqueJaHaviaSidoBaixado);
