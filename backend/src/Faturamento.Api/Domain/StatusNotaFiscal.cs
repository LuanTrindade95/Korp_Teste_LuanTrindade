namespace Faturamento.Api.Domain;

/// <summary>Situação de uma nota fiscal.</summary>
public enum StatusNotaFiscal
{
    /// <summary>Nota em edição. Só notas abertas podem ser alteradas, excluídas ou impressas.</summary>
    Aberta = 1,

    /// <summary>Nota impressa. O saldo dos produtos já foi baixado e a nota é imutável.</summary>
    Fechada = 2
}
