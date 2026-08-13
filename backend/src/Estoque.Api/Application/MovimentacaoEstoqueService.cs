using Estoque.Api.Contracts;
using Estoque.Api.Data;
using Estoque.Api.Domain;
using Estoque.Api.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Estoque.Api.Application;

/// <summary>
/// Aplica movimentações de estoque de forma atômica, idempotente e segura sob concorrência.
///
/// São três garantias combinadas:
/// <list type="bullet">
///   <item><description><b>Atomicidade</b>: todos os itens são baixados dentro de uma transação — ou tudo, ou nada.</description></item>
///   <item><description><b>Idempotência</b>: a chave <c>Idempotency-Key</c> tem índice único; requisição repetida devolve o resultado original sem baixar de novo.</description></item>
///   <item><description><b>Concorrência</b>: o campo <c>Versao</c> é token de concorrência otimista; se outra transação alterou o saldo no meio do caminho, a operação é refeita sobre o saldo novo.</description></item>
/// </list>
/// </summary>
public sealed class MovimentacaoEstoqueService(EstoqueDbContext db, ILogger<MovimentacaoEstoqueService> logger)
{
    /// <summary>Número de tentativas antes de desistir de um conflito de concorrência.</summary>
    private const int MaximoTentativas = 5;

    /// <summary>Código de erro do SQLite para violação de restrição (inclui índice único).</summary>
    private const int SqliteErroRestricao = 19;

    /// <summary>Aplica uma baixa de estoque.</summary>
    /// <param name="chaveIdempotencia">Valor do header <c>Idempotency-Key</c>.</param>
    /// <param name="request">Itens a movimentar, já validados.</param>
    /// <param name="ct">Token de cancelamento da requisição.</param>
    /// <returns>O movimento aplicado (ou o já existente, quando a requisição é repetida).</returns>
    /// <exception cref="RegraDeNegocioException">
    /// Produto inexistente, saldo insuficiente ou conflito de concorrência não resolvido.
    /// </exception>
    public async Task<MovimentoDto> BaixarAsync(
        string chaveIdempotencia, BaixaEstoqueRequest request, CancellationToken ct)
    {
        // Caminho rápido da idempotência: a chave já foi processada antes.
        var jaAplicado = await ObterPorChaveAsync(chaveIdempotencia, ct);
        if (jaAplicado is not null)
        {
            logger.LogInformation(
                "Requisição repetida detectada para a chave {Chave}; devolvendo o movimento {MovimentoId} sem alterar saldo",
                chaveIdempotencia, jaAplicado.Id);
            return Mapear(jaAplicado, reprocessado: true);
        }

        var itensAgregados = AgregarItens(request.Itens!);

        for (var tentativa = 1; tentativa <= MaximoTentativas; tentativa++)
        {
            try
            {
                var movimento = await AplicarAsync(chaveIdempotencia, request, itensAgregados, ct);
                return Mapear(movimento, reprocessado: false);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Outra transação alterou o saldo entre a leitura e a gravação.
                // Descarta o estado em memória e refaz a validação sobre o saldo atual.
                db.ChangeTracker.Clear();

                logger.LogWarning(
                    "Conflito de concorrência na chave {Chave} (tentativa {Tentativa}/{Maximo})",
                    chaveIdempotencia, tentativa, MaximoTentativas);

                if (tentativa == MaximoTentativas)
                {
                    throw RegraDeNegocioException.ConflitoDeConcorrencia();
                }

                await Task.Delay(20 * tentativa, ct);
            }
            catch (DbUpdateException ex) when (EhViolacaoDeRestricao(ex))
            {
                // Duas requisições com a MESMA chave chegaram ao mesmo tempo: uma gravou
                // primeiro e a outra bateu no índice único. A segunda vira uma repetição.
                db.ChangeTracker.Clear();

                var existente = await ObterPorChaveAsync(chaveIdempotencia, ct)
                    ?? throw new InvalidOperationException(
                        $"Violação de restrição ao gravar o movimento da chave '{chaveIdempotencia}', " +
                        "mas nenhum movimento correspondente foi encontrado.", ex);

                logger.LogInformation(
                    "Corrida de idempotência resolvida para a chave {Chave}; devolvendo o movimento {MovimentoId}",
                    chaveIdempotencia, existente.Id);

                return Mapear(existente, reprocessado: true);
            }
        }

        throw RegraDeNegocioException.ConflitoDeConcorrencia();
    }

    /// <summary>Lista os movimentos aplicados, do mais recente para o mais antigo.</summary>
    /// <param name="referenciaExterna">Filtro opcional pelo documento de origem.</param>
    /// <param name="pagina">Página desejada (base 1).</param>
    /// <param name="tamanhoPagina">Itens por página.</param>
    /// <param name="ct">Token de cancelamento da requisição.</param>
    /// <returns>Página de movimentos.</returns>
    public async Task<PaginaDto<MovimentoDto>> ListarAsync(
        string? referenciaExterna, int? pagina, int? tamanhoPagina, CancellationToken ct)
    {
        var (paginaAtual, tamanho) = Validacao.NormalizarPaginacao(pagina, tamanhoPagina);

        var consulta = db.Movimentos.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(referenciaExterna))
        {
            var referencia = referenciaExterna.Trim();
            consulta = consulta.Where(m => m.ReferenciaExterna == referencia);
        }

        var total = await consulta.CountAsync(ct);

        var movimentos = await consulta
            .Include(m => m.Itens)
            .OrderByDescending(m => m.CriadoEm)
            .Skip((paginaAtual - 1) * tamanho)
            .Take(tamanho)
            .ToListAsync(ct);

        var itens = movimentos.Select(m => Mapear(m, reprocessado: false)).ToList();
        return new PaginaDto<MovimentoDto>(itens, total, paginaAtual, tamanho);
    }

    /// <summary>Executa a baixa dentro de uma transação.</summary>
    private async Task<MovimentoEstoque> AplicarAsync(
        string chaveIdempotencia,
        BaixaEstoqueRequest request,
        IReadOnlyDictionary<Guid, int> itensAgregados,
        CancellationToken ct)
    {
        await using var transacao = await db.Database.BeginTransactionAsync(ct);

        var ids = itensAgregados.Keys.ToArray();
        var produtos = await db.Produtos.Where(p => ids.Contains(p.Id)).ToListAsync(ct);

        var faltantes = ids.Except(produtos.Select(p => p.Id)).ToArray();
        if (faltantes.Length > 0)
        {
            throw RegraDeNegocioException.ProdutoNaoEncontrado(faltantes);
        }

        var semSaldo = produtos
            .Where(p => p.Saldo < itensAgregados[p.Id])
            .Select(p => (object)new
            {
                produtoId = p.Id,
                codigo = p.Codigo,
                descricao = p.Descricao,
                saldoDisponivel = p.Saldo,
                quantidadeSolicitada = itensAgregados[p.Id]
            })
            .ToList();

        if (semSaldo.Count > 0)
        {
            throw RegraDeNegocioException.SaldoInsuficiente(semSaldo);
        }

        var movimento = new MovimentoEstoque
        {
            ChaveIdempotencia = chaveIdempotencia,
            Origem = request.Origem!.Trim(),
            ReferenciaExterna = request.ReferenciaExterna?.Trim(),
            Tipo = TipoMovimento.Saida
        };

        var agora = DateTime.UtcNow;

        foreach (var produto in produtos)
        {
            var quantidade = itensAgregados[produto.Id];
            var saldoAnterior = produto.Saldo;

            produto.Saldo = saldoAnterior - quantidade;
            produto.Versao++;
            produto.AtualizadoEm = agora;

            movimento.Itens.Add(new MovimentoEstoqueItem
            {
                ProdutoId = produto.Id,
                ProdutoCodigo = produto.Codigo,
                ProdutoDescricao = produto.Descricao,
                Quantidade = quantidade,
                SaldoAnterior = saldoAnterior,
                SaldoAtual = produto.Saldo
            });
        }

        db.Movimentos.Add(movimento);
        await db.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);

        logger.LogInformation(
            "Baixa aplicada: movimento {MovimentoId}, origem {Origem}, referência {Referencia}, {Quantidade} item(ns)",
            movimento.Id, movimento.Origem, movimento.ReferenciaExterna, movimento.Itens.Count);

        return movimento;
    }

    /// <summary>Busca um movimento já gravado pela chave de idempotência.</summary>
    private Task<MovimentoEstoque?> ObterPorChaveAsync(string chave, CancellationToken ct) =>
        db.Movimentos.AsNoTracking()
            .Include(m => m.Itens)
            .FirstOrDefaultAsync(m => m.ChaveIdempotencia == chave, ct);

    /// <summary>
    /// Soma as quantidades por produto. A mesma nota pode listar o mesmo produto em duas
    /// linhas; agregando antes, a validação de saldo considera o total real e cada produto
    /// é tocado uma única vez.
    /// </summary>
    private static Dictionary<Guid, int> AgregarItens(IEnumerable<ItemBaixaRequest> itens) =>
        itens.GroupBy(i => i.ProdutoId)
             .ToDictionary(g => g.Key, g => g.Sum(i => i.Quantidade));

    /// <summary>Identifica violação de restrição do SQLite (índice único da chave de idempotência).</summary>
    private static bool EhViolacaoDeRestricao(DbUpdateException ex) =>
        ex.InnerException is SqliteException { SqliteErrorCode: SqliteErroRestricao };

    /// <summary>Converte o movimento em DTO de resposta.</summary>
    private static MovimentoDto Mapear(MovimentoEstoque movimento, bool reprocessado) => new(
        movimento.Id,
        movimento.ChaveIdempotencia,
        movimento.Tipo,
        movimento.Origem,
        movimento.ReferenciaExterna,
        movimento.CriadoEm,
        reprocessado,
        movimento.Itens
            .Select(i => new ItemMovimentoDto(
                i.ProdutoId, i.ProdutoCodigo, i.ProdutoDescricao, i.Quantidade, i.SaldoAnterior, i.SaldoAtual))
            .ToList());
}
