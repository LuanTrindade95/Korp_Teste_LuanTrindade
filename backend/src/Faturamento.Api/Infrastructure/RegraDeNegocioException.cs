namespace Faturamento.Api.Infrastructure;

/// <summary>
/// Exceção de regra de negócio do Faturamento. Carrega um código estável e o status HTTP
/// correspondente para que o handler global produza um ProblemDetails consistente.
/// </summary>
public sealed class RegraDeNegocioException : Exception
{
    /// <summary>Código estável do erro (ex.: <c>NOTA_NAO_ESTA_ABERTA</c>).</summary>
    public string Codigo { get; }

    /// <summary>Status HTTP que o erro deve produzir.</summary>
    public int StatusCode { get; }

    /// <summary>Dados adicionais anexados ao ProblemDetails.</summary>
    public IReadOnlyDictionary<string, object?> Detalhes { get; }

    /// <summary>Cria uma exceção de regra de negócio.</summary>
    /// <param name="codigo">Código estável do erro.</param>
    /// <param name="mensagem">Mensagem legível, já em português, exibível ao usuário.</param>
    /// <param name="statusCode">Status HTTP correspondente.</param>
    /// <param name="detalhes">Dados adicionais opcionais.</param>
    public RegraDeNegocioException(
        string codigo,
        string mensagem,
        int statusCode = StatusCodes.Status409Conflict,
        IReadOnlyDictionary<string, object?>? detalhes = null)
        : base(mensagem)
    {
        Codigo = codigo;
        StatusCode = statusCode;
        Detalhes = detalhes ?? new Dictionary<string, object?>();
    }

    /// <summary>A nota não está aberta e por isso não pode ser alterada nem impressa.</summary>
    public static RegraDeNegocioException NotaNaoEstaAberta(int numero, string statusAtual) => new(
        "NOTA_NAO_ESTA_ABERTA",
        $"A nota {numero} está {statusAtual.ToLowerInvariant()}. Somente notas com status Aberta podem ser impressas ou alteradas.",
        StatusCodes.Status409Conflict,
        new Dictionary<string, object?> { ["numero"] = numero, ["statusAtual"] = statusAtual });

    /// <summary>A nota não possui itens.</summary>
    public static RegraDeNegocioException NotaSemItens(int numero) => new(
        "NOTA_SEM_ITENS",
        $"A nota {numero} não possui itens. Inclua ao menos um produto antes de imprimir.",
        StatusCodes.Status422UnprocessableEntity,
        new Dictionary<string, object?> { ["numero"] = numero });

    /// <summary>Um ou mais produtos informados não existem no serviço de Estoque.</summary>
    public static RegraDeNegocioException ProdutoInexistente(IEnumerable<Guid> ids) => new(
        "PRODUTO_NAO_ENCONTRADO",
        "Um ou mais produtos informados não existem no cadastro do Estoque.",
        StatusCodes.Status422UnprocessableEntity,
        new Dictionary<string, object?> { ["produtosNaoEncontrados"] = ids.ToArray() });

    /// <summary>Disputa de concorrência não resolvida após as tentativas configuradas.</summary>
    public static RegraDeNegocioException ConflitoDeConcorrencia() => new(
        "CONFLITO_CONCORRENCIA",
        "A nota está sendo alterada por outra operação. Tente novamente.",
        StatusCodes.Status409Conflict);
}
