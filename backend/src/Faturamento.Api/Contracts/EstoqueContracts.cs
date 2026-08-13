namespace Faturamento.Api.Contracts;

/// <summary>
/// Produto como o serviço de Estoque o expõe. É um contrato de integração: o Faturamento
/// só conhece o que a API do Estoque devolve, nunca as entidades dele.
/// </summary>
/// <param name="Id">Identificador do produto no Estoque.</param>
/// <param name="Codigo">Código de negócio do produto.</param>
/// <param name="Descricao">Descrição do produto.</param>
/// <param name="Saldo">Saldo disponível informado pelo Estoque.</param>
public record ProdutoEstoqueDto(Guid Id, string Codigo, string Descricao, int Saldo);

/// <summary>Item enviado ao Estoque em uma requisição de baixa.</summary>
/// <param name="ProdutoId">Produto a movimentar.</param>
/// <param name="Quantidade">Quantidade a baixar.</param>
public record ItemBaixaEstoqueRequest(Guid ProdutoId, int Quantidade);

/// <summary>Requisição de baixa enviada ao serviço de Estoque.</summary>
/// <param name="Origem">Sistema chamador.</param>
/// <param name="ReferenciaExterna">Documento de origem (id da nota).</param>
/// <param name="Itens">Itens a baixar.</param>
public record BaixaEstoqueRequest(string Origem, string ReferenciaExterna, IReadOnlyList<ItemBaixaEstoqueRequest> Itens);

/// <summary>Resultado de um item movimentado, como devolvido pelo Estoque.</summary>
/// <param name="ProdutoId">Produto movimentado.</param>
/// <param name="Codigo">Código do produto.</param>
/// <param name="Descricao">Descrição do produto.</param>
/// <param name="Quantidade">Quantidade movimentada.</param>
/// <param name="SaldoAnterior">Saldo antes da baixa.</param>
/// <param name="SaldoAtual">Saldo depois da baixa.</param>
public record ItemMovimentoEstoqueDto(
    Guid ProdutoId,
    string Codigo,
    string Descricao,
    int Quantidade,
    int SaldoAnterior,
    int SaldoAtual);

/// <summary>Movimento de estoque devolvido pelo serviço de Estoque.</summary>
/// <param name="MovimentoId">Identificador do movimento.</param>
/// <param name="ChaveIdempotencia">Chave de idempotência usada na chamada.</param>
/// <param name="AplicadoEm">Data/hora (UTC) da aplicação.</param>
/// <param name="Reprocessado"><c>true</c> quando o Estoque reconheceu a chamada como repetida.</param>
/// <param name="Itens">Itens movimentados com saldo antes/depois.</param>
public record MovimentoEstoqueDto(
    Guid MovimentoId,
    string ChaveIdempotencia,
    DateTime AplicadoEm,
    bool Reprocessado,
    IReadOnlyList<ItemMovimentoEstoqueDto> Itens);
