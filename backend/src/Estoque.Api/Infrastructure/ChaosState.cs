namespace Estoque.Api.Infrastructure;

/// <summary>Modo de falha simulada no serviço de Estoque.</summary>
public enum ModoFalha
{
    /// <summary>Responde 503 imediatamente (serviço fora do ar).</summary>
    Erro = 1,

    /// <summary>Segura a requisição além do timeout do chamador (serviço lento/travado).</summary>
    Lentidao = 2
}

/// <summary>
/// Estado, em memória, da simulação de falha exigida pelo requisito "Tratamento de Falhas".
/// Ligando a simulação, os endpoints de negócio do Estoque passam a falhar e o Faturamento
/// precisa lidar com isso — sem que seja necessário derrubar o processo na mão.
/// </summary>
public sealed class ChaosState
{
    private readonly Lock _trava = new();
    private bool _habilitado;
    private ModoFalha _modo = ModoFalha.Erro;
    private int _atrasoMs = 8000;

    /// <summary>Indica se a simulação de falha está ativa.</summary>
    public bool Habilitado
    {
        get { lock (_trava) { return _habilitado; } }
    }

    /// <summary>Modo de falha atualmente configurado.</summary>
    public ModoFalha Modo
    {
        get { lock (_trava) { return _modo; } }
    }

    /// <summary>Atraso aplicado no modo <see cref="ModoFalha.Lentidao"/>, em milissegundos.</summary>
    public int AtrasoMs
    {
        get { lock (_trava) { return _atrasoMs; } }
    }

    /// <summary>Liga ou desliga a simulação de falha.</summary>
    /// <param name="habilitado">Novo estado da simulação.</param>
    /// <param name="modo">Modo de falha a aplicar quando habilitada.</param>
    /// <param name="atrasoMs">Atraso do modo lentidão, limitado entre 1s e 60s.</param>
    public void Configurar(bool habilitado, ModoFalha modo, int? atrasoMs)
    {
        lock (_trava)
        {
            _habilitado = habilitado;
            _modo = modo;
            if (atrasoMs is > 0)
            {
                _atrasoMs = Math.Clamp(atrasoMs.Value, 1000, 60000);
            }
        }
    }
}
