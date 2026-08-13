using Estoque.Api.Domain;

namespace Estoque.Api.Contracts;

/// <summary>Item de uma requisição de baixa de estoque.</summary>
/// <param name="ProdutoId">Produto a ser movimentado.</param>
/// <param name="Quantidade">Quantidade a baixar (positiva).</param>
public record ItemBaixaRequest(Guid ProdutoId, int Quantidade);

/// <summary>Requisição de baixa atômica de estoque.</summary>
/// <param name="Origem">Sistema chamador (ex.: <c>Faturamento</c>).</param>
/// <param name="ReferenciaExterna">Documento de origem (ex.: id da nota fiscal).</param>
/// <param name="Itens">Itens a movimentar. Ou todos são baixados, ou nenhum é.</param>
public record BaixaEstoqueRequest(string? Origem, string? ReferenciaExterna, List<ItemBaixaRequest>? Itens)
{
    /// <summary>Valida a requisição de baixa.</summary>
    /// <returns>Dicionário de erros por campo; vazio quando a entrada é válida.</returns>
    public Dictionary<string, string[]> Validar()
    {
        var erros = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(Origem))
        {
            erros.Adicionar("origem", "Informe a origem da movimentação.");
        }

        if (Itens is null || Itens.Count == 0)
        {
            erros.Adicionar("itens", "Informe ao menos um item para movimentar.");
            return erros;
        }

        for (var i = 0; i < Itens.Count; i++)
        {
            var item = Itens[i];

            if (item.ProdutoId == Guid.Empty)
            {
                erros.Adicionar($"itens[{i}].produtoId", "Informe o produto.");
            }

            if (item.Quantidade <= 0)
            {
                erros.Adicionar($"itens[{i}].quantidade", "A quantidade deve ser maior que zero.");
            }
        }

        return erros;
    }
}

/// <summary>Resultado de um item movimentado.</summary>
/// <param name="ProdutoId">Produto movimentado.</param>
/// <param name="Codigo">Código do produto.</param>
/// <param name="Descricao">Descrição do produto.</param>
/// <param name="Quantidade">Quantidade movimentada.</param>
/// <param name="SaldoAnterior">Saldo antes da movimentação.</param>
/// <param name="SaldoAtual">Saldo depois da movimentação.</param>
public record ItemMovimentoDto(
    Guid ProdutoId,
    string Codigo,
    string Descricao,
    int Quantidade,
    int SaldoAnterior,
    int SaldoAtual);

/// <summary>Resultado de uma movimentação de estoque.</summary>
/// <param name="MovimentoId">Identificador do movimento gravado.</param>
/// <param name="ChaveIdempotencia">Chave de idempotência usada.</param>
/// <param name="Tipo">Natureza do movimento.</param>
/// <param name="Origem">Sistema chamador.</param>
/// <param name="ReferenciaExterna">Documento de origem.</param>
/// <param name="AplicadoEm">Data/hora (UTC) em que o movimento foi aplicado.</param>
/// <param name="Reprocessado">
/// <c>true</c> quando a requisição era uma repetição e o resultado veio do movimento já
/// existente, sem alterar saldo novamente.
/// </param>
/// <param name="Itens">Itens movimentados.</param>
public record MovimentoDto(
    Guid MovimentoId,
    string ChaveIdempotencia,
    TipoMovimento Tipo,
    string Origem,
    string? ReferenciaExterna,
    DateTime AplicadoEm,
    bool Reprocessado,
    IReadOnlyList<ItemMovimentoDto> Itens);

/// <summary>Estado da simulação de falha do serviço.</summary>
/// <param name="Habilitado">Indica se a simulação está ativa.</param>
/// <param name="Modo">Modo de falha configurado.</param>
/// <param name="AtrasoMs">Atraso aplicado no modo lentidão.</param>
public record ChaosDto(bool Habilitado, ModoFalhaDto Modo, int AtrasoMs);

/// <summary>Modo de falha aceito pelo endpoint de diagnóstico.</summary>
public enum ModoFalhaDto
{
    /// <summary>Responde 503 imediatamente.</summary>
    Erro = 1,

    /// <summary>Segura a requisição para estourar o timeout do chamador.</summary>
    Lentidao = 2
}

/// <summary>Requisição para ligar/desligar a simulação de falha.</summary>
/// <param name="Habilitado">Novo estado da simulação.</param>
/// <param name="Modo">Modo de falha (padrão: <c>Erro</c>).</param>
/// <param name="AtrasoMs">Atraso do modo lentidão, entre 1000 e 60000 ms.</param>
public record ChaosRequest(bool Habilitado, ModoFalhaDto? Modo, int? AtrasoMs);
