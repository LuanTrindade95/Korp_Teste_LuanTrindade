namespace Faturamento.Api.Infrastructure;

/// <summary>
/// O serviço de Estoque não pôde ser alcançado: fora do ar, lento além do timeout, erro
/// 5xx ou circuito aberto. É uma falha de infraestrutura — a nota não é alterada e o
/// usuário é orientado a tentar de novo.
/// </summary>
public sealed class EstoqueIndisponivelException(string mensagem, Exception? interna = null)
    : Exception(mensagem, interna)
{
    /// <summary>Código estável do erro devolvido ao cliente.</summary>
    public const string Codigo = "ESTOQUE_INDISPONIVEL";
}

/// <summary>
/// O serviço de Estoque respondeu, mas recusou a operação por uma regra de negócio dele
/// (ex.: saldo insuficiente). Não é uma falha de infraestrutura: repetir a chamada daria o
/// mesmo resultado, então o erro é repassado ao usuário como veio.
/// </summary>
public sealed class EstoqueRecusouException(
    string codigo,
    string mensagem,
    int statusCode,
    IReadOnlyDictionary<string, object?>? detalhes = null)
    : Exception(mensagem)
{
    /// <summary>Código de erro devolvido pelo Estoque (ex.: <c>SALDO_INSUFICIENTE</c>).</summary>
    public string Codigo { get; } = codigo;

    /// <summary>Status HTTP devolvido pelo Estoque.</summary>
    public int StatusCode { get; } = statusCode;

    /// <summary>Dados adicionais devolvidos pelo Estoque (ex.: itens sem saldo).</summary>
    public IReadOnlyDictionary<string, object?> Detalhes { get; } = detalhes ?? new Dictionary<string, object?>();
}
