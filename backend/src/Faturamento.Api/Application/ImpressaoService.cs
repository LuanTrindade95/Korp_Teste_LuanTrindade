using Faturamento.Api.Contracts;
using Faturamento.Api.Data;
using Faturamento.Api.Domain;
using Faturamento.Api.Infrastructure;
using Faturamento.Api.Integracao;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Faturamento.Api.Application;

/// <summary>
/// Orquestra a impressão de uma nota fiscal — o ponto onde os dois microsserviços se
/// encontram.
///
/// A ordem das operações é deliberada: o estoque é baixado <b>antes</b> de a nota ser
/// fechada. Se o Estoque estiver fora do ar, a nota permanece Aberta e o usuário pode
/// tentar de novo; se a baixa der certo mas a gravação local falhar, a próxima tentativa
/// reenvia a <b>mesma</b> chave de idempotência, o Estoque devolve o movimento já aplicado
/// (sem debitar de novo) e a nota é finalmente fechada. Em nenhum dos caminhos o saldo é
/// debitado duas vezes ou uma nota é fechada sem baixa.
/// </summary>
public sealed class ImpressaoService(
    FaturamentoDbContext db,
    EstoqueClient estoque,
    IOptions<ImpressaoOptions> opcoes,
    ILogger<ImpressaoService> logger)
{
    /// <summary>Imprime a nota: baixa o estoque e fecha o documento.</summary>
    /// <param name="id">Identificador da nota.</param>
    /// <param name="ct">Token de cancelamento da requisição.</param>
    /// <returns>O resultado da impressão, ou <c>null</c> quando a nota não existe.</returns>
    /// <exception cref="RegraDeNegocioException">Quando a nota não está aberta ou está sem itens.</exception>
    /// <exception cref="EstoqueRecusouException">Quando falta saldo para algum produto.</exception>
    /// <exception cref="EstoqueIndisponivelException">Quando o Estoque não pôde ser alcançado.</exception>
    public async Task<ResultadoImpressaoDto?> ImprimirAsync(Guid id, CancellationToken ct)
    {
        var nota = await db.Notas.Include(n => n.Itens).FirstOrDefaultAsync(n => n.Id == id, ct);
        if (nota is null)
        {
            return null;
        }

        NotaFiscalService.GarantirAberta(nota);

        if (nota.Itens.Count == 0)
        {
            throw RegraDeNegocioException.NotaSemItens(nota.Numero);
        }

        logger.LogInformation("Iniciando impressão da nota {Numero}", nota.Numero);

        // Atraso puramente de demonstração, para o indicador de processamento aparecer na tela.
        if (opcoes.Value.AtrasoSimuladoMs > 0)
        {
            await Task.Delay(opcoes.Value.AtrasoSimuladoMs, ct);
        }

        var requisicao = new BaixaEstoqueRequest(
            Origem: "Faturamento",
            ReferenciaExterna: nota.Id.ToString("D"),
            Itens: [.. nota.Itens.Select(i => new ItemBaixaEstoqueRequest(i.ProdutoId, i.Quantidade))]);

        var movimento = await estoque.BaixarAsync(nota.ChaveIdempotenciaImpressao, requisicao, ct);

        nota.Status = StatusNotaFiscal.Fechada;
        nota.ImpressaEm = DateTime.UtcNow;
        nota.Versao++;

        await db.SaveChangesAsync(ct);

        if (movimento.Reprocessado)
        {
            logger.LogWarning(
                "Nota {Numero} fechada a partir de uma baixa já existente no Estoque (movimento {MovimentoId}); " +
                "o saldo não foi debitado novamente",
                nota.Numero, movimento.MovimentoId);
        }
        else
        {
            logger.LogInformation(
                "Nota {Numero} impressa e fechada; movimento de estoque {MovimentoId} aplicado",
                nota.Numero, movimento.MovimentoId);
        }

        return new ResultadoImpressaoDto(
            NotaFiscalService.Mapear(nota),
            movimento,
            movimento.Reprocessado);
    }
}
