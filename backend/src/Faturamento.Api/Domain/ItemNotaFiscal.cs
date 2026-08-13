namespace Faturamento.Api.Domain;

/// <summary>
/// Item de uma nota fiscal. O código e a descrição do produto são gravados como cópia
/// (snapshot) no momento em que o item entra na nota: o Faturamento não tem acesso ao banco
/// do Estoque e a nota precisa continuar legível mesmo se o produto for renomeado depois.
/// </summary>
public class ItemNotaFiscal
{
    /// <summary>Identificador interno do item.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Nota à qual o item pertence.</summary>
    public Guid NotaFiscalId { get; set; }

    /// <summary>Identificador do produto no serviço de Estoque.</summary>
    public Guid ProdutoId { get; set; }

    /// <summary>Código do produto no momento da inclusão.</summary>
    public string ProdutoCodigo { get; set; } = string.Empty;

    /// <summary>Descrição do produto no momento da inclusão.</summary>
    public string ProdutoDescricao { get; set; } = string.Empty;

    /// <summary>Quantidade do produto na nota.</summary>
    public int Quantidade { get; set; }

    /// <summary>Navegação para a nota.</summary>
    public NotaFiscal? Nota { get; set; }
}
