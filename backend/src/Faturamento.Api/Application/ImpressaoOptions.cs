namespace Faturamento.Api.Application;

/// <summary>Configuração do fluxo de impressão de notas fiscais.</summary>
public sealed class ImpressaoOptions
{
    /// <summary>Nome da seção em <c>appsettings.json</c>.</summary>
    public const string Secao = "Impressao";

    /// <summary>
    /// Atraso artificial aplicado antes da baixa de estoque, em milissegundos.
    ///
    /// Existe apenas para que o indicador de processamento da tela seja visível na
    /// demonstração — em produção o valor seria zero. Configurável por appsettings.
    /// </summary>
    public int AtrasoSimuladoMs { get; set; } = 1200;
}
