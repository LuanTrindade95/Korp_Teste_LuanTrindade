namespace Estoque.Api.Contracts;

/// <summary>Representação de um produto exposta pela API.</summary>
/// <param name="Id">Identificador interno.</param>
/// <param name="Codigo">Código de negócio (único).</param>
/// <param name="Descricao">Nome/descrição do produto.</param>
/// <param name="Saldo">Quantidade disponível.</param>
/// <param name="Versao">Versão usada no controle de concorrência otimista.</param>
/// <param name="CriadoEm">Data/hora (UTC) de criação.</param>
/// <param name="AtualizadoEm">Data/hora (UTC) da última alteração.</param>
public record ProdutoDto(
    Guid Id,
    string Codigo,
    string Descricao,
    int Saldo,
    int Versao,
    DateTime CriadoEm,
    DateTime AtualizadoEm);

/// <summary>Dados de entrada para criar ou atualizar um produto.</summary>
/// <param name="Codigo">Código de negócio (obrigatório, único).</param>
/// <param name="Descricao">Nome/descrição (obrigatório).</param>
/// <param name="Saldo">Saldo em estoque (obrigatório, não negativo).</param>
public record SalvarProdutoRequest(string? Codigo, string? Descricao, int? Saldo)
{
    /// <summary>Valida os campos obrigatórios do produto.</summary>
    /// <returns>Dicionário de erros por campo; vazio quando a entrada é válida.</returns>
    public Dictionary<string, string[]> Validar()
    {
        var erros = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(Codigo))
        {
            erros.Adicionar("codigo", "Informe o código do produto.");
        }
        else if (Codigo.Trim().Length > 30)
        {
            erros.Adicionar("codigo", "O código deve ter no máximo 30 caracteres.");
        }

        if (string.IsNullOrWhiteSpace(Descricao))
        {
            erros.Adicionar("descricao", "Informe a descrição do produto.");
        }
        else if (Descricao.Trim().Length > 160)
        {
            erros.Adicionar("descricao", "A descrição deve ter no máximo 160 caracteres.");
        }

        if (Saldo is null)
        {
            erros.Adicionar("saldo", "Informe o saldo do produto.");
        }
        else if (Saldo < 0)
        {
            erros.Adicionar("saldo", "O saldo não pode ser negativo.");
        }
        else if (Saldo > 1_000_000)
        {
            erros.Adicionar("saldo", "O saldo deve ser no máximo 1.000.000.");
        }

        return erros;
    }
}
