namespace Estoque.Api.Domain;

/// <summary>
/// Produto controlado pelo serviço de Estoque. O <see cref="Saldo"/> é a quantidade
/// disponível e nunca pode ficar negativo.
/// </summary>
public class Produto
{
    /// <summary>Identificador interno do produto.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Código de negócio do produto. Único em todo o catálogo.</summary>
    public string Codigo { get; set; } = string.Empty;

    /// <summary>Nome/descrição do produto.</summary>
    public string Descricao { get; set; } = string.Empty;

    /// <summary>Quantidade disponível em estoque.</summary>
    public int Saldo { get; set; }

    /// <summary>
    /// Token de concorrência otimista. É incrementado a cada alteração de saldo e entra
    /// na cláusula WHERE do UPDATE, fazendo com que duas baixas simultâneas do mesmo
    /// produto não possam sobrescrever uma à outra (lost update).
    /// </summary>
    public int Versao { get; set; }

    /// <summary>Data/hora (UTC) de criação do registro.</summary>
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    /// <summary>Data/hora (UTC) da última alteração do registro.</summary>
    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;
}
