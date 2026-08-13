namespace Faturamento.Api.Integracao;

/// <summary>
/// Configuração da integração com o microsserviço de Estoque, incluindo os parâmetros da
/// política de resiliência (Polly). Tudo é ajustável por <c>appsettings.json</c> para que a
/// demonstração de falha possa ser calibrada sem recompilar.
/// </summary>
public sealed class EstoqueOptions
{
    /// <summary>Nome da seção em <c>appsettings.json</c>.</summary>
    public const string Secao = "Estoque";

    /// <summary>Endereço base do serviço de Estoque.</summary>
    public string BaseUrl { get; set; } = "http://localhost:5101";

    /// <summary>Tempo máximo de cada tentativa individual, em segundos.</summary>
    public int TimeoutPorTentativaSegundos { get; set; } = 4;

    /// <summary>Tempo máximo somando todas as tentativas, em segundos.</summary>
    public int TimeoutTotalSegundos { get; set; } = 20;

    /// <summary>Quantidade de novas tentativas após a primeira falha.</summary>
    public int MaximoTentativas { get; set; } = 3;

    /// <summary>Atraso base entre tentativas, em milissegundos (com backoff exponencial e jitter).</summary>
    public int AtrasoEntreTentativasMs { get; set; } = 300;

    /// <summary>Proporção de falhas na janela que abre o circuito (0 a 1).</summary>
    public double ProporcaoFalhaCircuito { get; set; } = 0.5;

    /// <summary>Mínimo de chamadas na janela antes de o circuito poder abrir.</summary>
    public int MinimoChamadasCircuito { get; set; } = 5;

    /// <summary>Janela de amostragem do circuito, em segundos.</summary>
    public int JanelaCircuitoSegundos { get; set; } = 30;

    /// <summary>Tempo que o circuito permanece aberto antes de testar a recuperação, em segundos.</summary>
    public int PausaCircuitoSegundos { get; set; } = 5;
}
