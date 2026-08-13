namespace Faturamento.Api.Contracts;

/// <summary>Página de resultados devolvida pelas listagens.</summary>
/// <typeparam name="T">Tipo do item listado.</typeparam>
/// <param name="Itens">Itens da página atual.</param>
/// <param name="Total">Total de registros que atendem ao filtro.</param>
/// <param name="Pagina">Número da página atual (base 1).</param>
/// <param name="TamanhoPagina">Quantidade de itens por página.</param>
public record PaginaDto<T>(IReadOnlyList<T> Itens, int Total, int Pagina, int TamanhoPagina)
{
    /// <summary>Quantidade total de páginas disponíveis.</summary>
    public int TotalPaginas => TamanhoPagina <= 0 ? 0 : (int)Math.Ceiling(Total / (double)TamanhoPagina);
}

/// <summary>Utilitários de validação de entrada compartilhados pelos contratos.</summary>
public static class Validacao
{
    /// <summary>Tamanho máximo de página aceito pelas listagens.</summary>
    public const int TamanhoPaginaMaximo = 100;

    /// <summary>Adiciona uma mensagem de erro ao dicionário de validação.</summary>
    /// <param name="erros">Dicionário acumulador de erros.</param>
    /// <param name="campo">Nome do campo, em camelCase, como chega no JSON.</param>
    /// <param name="mensagem">Mensagem exibível ao usuário.</param>
    public static void Adicionar(this Dictionary<string, string[]> erros, string campo, string mensagem)
    {
        erros[campo] = erros.TryGetValue(campo, out var existentes)
            ? [.. existentes, mensagem]
            : [mensagem];
    }

    /// <summary>Normaliza os parâmetros de paginação recebidos na query string.</summary>
    /// <param name="pagina">Página solicitada (base 1).</param>
    /// <param name="tamanhoPagina">Tamanho de página solicitado.</param>
    /// <returns>Par de valores já dentro dos limites aceitos.</returns>
    public static (int Pagina, int TamanhoPagina) NormalizarPaginacao(int? pagina, int? tamanhoPagina)
    {
        var paginaSegura = pagina is null or < 1 ? 1 : pagina.Value;
        var tamanhoSeguro = tamanhoPagina is null or < 1 ? 20 : Math.Min(tamanhoPagina.Value, TamanhoPaginaMaximo);
        return (paginaSegura, tamanhoSeguro);
    }
}
