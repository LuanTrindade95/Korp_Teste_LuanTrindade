namespace Faturamento.Api.Domain;

/// <summary>
/// Nota fiscal emitida pelo serviço de Faturamento. Nasce <see cref="StatusNotaFiscal.Aberta"/>
/// com numeração sequencial e passa para <see cref="StatusNotaFiscal.Fechada"/> quando é
/// impressa e o estoque é baixado com sucesso.
/// </summary>
public class NotaFiscal
{
    /// <summary>Identificador interno da nota.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Numeração sequencial da nota, controlada pelo serviço.</summary>
    public int Numero { get; set; }

    /// <summary>Situação atual da nota.</summary>
    public StatusNotaFiscal Status { get; set; } = StatusNotaFiscal.Aberta;

    /// <summary>Nome do cliente (opcional).</summary>
    public string? Cliente { get; set; }

    /// <summary>Data/hora (UTC) de criação.</summary>
    public DateTime CriadaEm { get; set; } = DateTime.UtcNow;

    /// <summary>Data/hora (UTC) da impressão, quando já impressa.</summary>
    public DateTime? ImpressaEm { get; set; }

    /// <summary>
    /// Chave de idempotência da impressão desta nota, gerada uma única vez na criação.
    /// Como ela é estável, qualquer repetição da impressão — retry do Polly, duplo clique
    /// do usuário ou reprocessamento após queda — chega ao Estoque com a mesma chave e o
    /// saldo é baixado uma única vez.
    /// </summary>
    public Guid ChaveIdempotenciaImpressao { get; set; } = Guid.NewGuid();

    /// <summary>Token de concorrência otimista da nota.</summary>
    public int Versao { get; set; }

    /// <summary>Itens da nota.</summary>
    public List<ItemNotaFiscal> Itens { get; set; } = [];
}
