namespace Faturamento.Api.Domain;

/// <summary>
/// Linha única que guarda o próximo número de nota a emitir.
///
/// Usar uma linha dedicada com token de concorrência é mais seguro do que calcular
/// <c>MAX(Numero) + 1</c>: se duas notas forem criadas ao mesmo tempo, a segunda gravação
/// falha no token, é refeita, e as duas saem com números diferentes e sem buraco.
/// </summary>
public class SequenciaNotaFiscal
{
    /// <summary>Identificador fixo da linha de sequência (sempre 1).</summary>
    public int Id { get; set; } = 1;

    /// <summary>Próximo número a ser atribuído a uma nota.</summary>
    public int ProximoNumero { get; set; } = 1;

    /// <summary>Token de concorrência otimista da sequência.</summary>
    public int Versao { get; set; }
}
