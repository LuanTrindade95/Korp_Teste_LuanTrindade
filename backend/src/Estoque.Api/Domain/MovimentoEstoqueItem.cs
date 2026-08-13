namespace Estoque.Api.Domain;

/// <summary>
/// Linha de um <see cref="MovimentoEstoque"/>. Guarda o saldo antes e depois para que o
/// movimento possa ser auditado (e reproduzido na resposta de uma requisição repetida)
/// sem depender do estado atual do produto.
/// </summary>
public class MovimentoEstoqueItem
{
    /// <summary>Identificador interno do item.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Movimento ao qual o item pertence.</summary>
    public Guid MovimentoEstoqueId { get; set; }

    /// <summary>Produto afetado.</summary>
    public Guid ProdutoId { get; set; }

    /// <summary>Código do produto no momento do movimento.</summary>
    public string ProdutoCodigo { get; set; } = string.Empty;

    /// <summary>Descrição do produto no momento do movimento.</summary>
    public string ProdutoDescricao { get; set; } = string.Empty;

    /// <summary>Quantidade movimentada (sempre positiva).</summary>
    public int Quantidade { get; set; }

    /// <summary>Saldo do produto antes da aplicação do movimento.</summary>
    public int SaldoAnterior { get; set; }

    /// <summary>Saldo do produto depois da aplicação do movimento.</summary>
    public int SaldoAtual { get; set; }

    /// <summary>Navegação para o movimento pai.</summary>
    public MovimentoEstoque? Movimento { get; set; }
}
