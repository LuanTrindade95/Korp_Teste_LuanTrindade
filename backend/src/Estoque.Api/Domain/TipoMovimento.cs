namespace Estoque.Api.Domain;

/// <summary>Natureza de um movimento de estoque.</summary>
public enum TipoMovimento
{
    /// <summary>Consumo de saldo (ex.: impressão de nota fiscal).</summary>
    Saida = 1,

    /// <summary>Reposição de saldo (ex.: estorno ou entrada de compra).</summary>
    Entrada = 2
}
