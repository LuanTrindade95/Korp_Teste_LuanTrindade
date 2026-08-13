namespace Estoque.Api.Infrastructure;

/// <summary>
/// Exceção de regra de negócio. Carrega um código estável (consumido pelo Faturamento e
/// pelo front-end para decidir a mensagem) e o status HTTP correspondente, de modo que o
/// handler global consiga traduzi-la em um ProblemDetails sem `if` espalhado pelos endpoints.
/// </summary>
public sealed class RegraDeNegocioException : Exception
{
    /// <summary>Código estável do erro (ex.: <c>SALDO_INSUFICIENTE</c>).</summary>
    public string Codigo { get; }

    /// <summary>Status HTTP que o erro deve produzir.</summary>
    public int StatusCode { get; }

    /// <summary>Dados adicionais anexados ao ProblemDetails (ex.: itens sem saldo).</summary>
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

    /// <summary>Produto informado não existe no catálogo.</summary>
    public static RegraDeNegocioException ProdutoNaoEncontrado(IEnumerable<Guid> ids) => new(
        "PRODUTO_NAO_ENCONTRADO",
        "Um ou mais produtos informados não existem no catálogo do Estoque.",
        StatusCodes.Status404NotFound,
        new Dictionary<string, object?> { ["produtosNaoEncontrados"] = ids.ToArray() });

    /// <summary>Já existe outro produto com o mesmo código.</summary>
    public static RegraDeNegocioException CodigoDuplicado(string codigo) => new(
        "CODIGO_DUPLICADO",
        $"Já existe um produto cadastrado com o código '{codigo}'.",
        StatusCodes.Status409Conflict,
        // Chave propositalmente diferente de "codigo": esse nome é reservado para o
        // código do erro no ProblemDetails e não pode ser sobrescrito por um detalhe.
        new Dictionary<string, object?> { ["codigoProduto"] = codigo });

    /// <summary>Não há saldo suficiente para atender a baixa.</summary>
    public static RegraDeNegocioException SaldoInsuficiente(IReadOnlyList<object> itens) => new(
        "SALDO_INSUFICIENTE",
        "Saldo insuficiente em estoque para um ou mais produtos.",
        StatusCodes.Status409Conflict,
        new Dictionary<string, object?> { ["itens"] = itens });

    /// <summary>Disputa de concorrência não resolvida após as tentativas configuradas.</summary>
    public static RegraDeNegocioException ConflitoDeConcorrencia() => new(
        "CONFLITO_CONCORRENCIA",
        "O saldo do produto está sendo alterado por outra operação. Tente novamente.",
        StatusCodes.Status409Conflict);
}
