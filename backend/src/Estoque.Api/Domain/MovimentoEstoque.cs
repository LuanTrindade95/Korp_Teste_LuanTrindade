namespace Estoque.Api.Domain;

/// <summary>
/// Registro imutável de uma movimentação de estoque já aplicada.
///
/// Além de servir como razão (ledger) auditável, esta tabela é o mecanismo de
/// idempotência: a <see cref="ChaveIdempotencia"/> tem índice único, então a mesma
/// requisição reenviada (retry do Polly, duplo clique, reprocessamento) encontra o
/// movimento já gravado e devolve o resultado original sem aplicar a baixa de novo.
/// </summary>
public class MovimentoEstoque
{
    /// <summary>Identificador interno do movimento.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Chave enviada pelo chamador no header <c>Idempotency-Key</c>. Única.</summary>
    public string ChaveIdempotencia { get; set; } = string.Empty;

    /// <summary>Sistema que originou o movimento (ex.: <c>Faturamento</c>).</summary>
    public string Origem { get; set; } = string.Empty;

    /// <summary>Identificador do documento de origem (ex.: id da nota fiscal).</summary>
    public string? ReferenciaExterna { get; set; }

    /// <summary>Natureza do movimento.</summary>
    public TipoMovimento Tipo { get; set; }

    /// <summary>Data/hora (UTC) em que o movimento foi aplicado.</summary>
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    /// <summary>Itens afetados pelo movimento.</summary>
    public List<MovimentoEstoqueItem> Itens { get; set; } = [];
}
