using Faturamento.Api.Contracts;
using Faturamento.Api.Data;
using Faturamento.Api.Domain;
using Faturamento.Api.Infrastructure;
using Faturamento.Api.Integracao;
using Microsoft.EntityFrameworkCore;

namespace Faturamento.Api.Application;

/// <summary>
/// Regras de cadastro de notas fiscais: numeração sequencial, montagem dos itens a partir
/// do catálogo do Estoque e a restrição de que só notas abertas podem ser alteradas.
/// </summary>
public sealed class NotaFiscalService(
    FaturamentoDbContext db,
    EstoqueClient estoque,
    ILogger<NotaFiscalService> logger)
{
    /// <summary>Número de tentativas ao disputar a sequência de numeração.</summary>
    private const int MaximoTentativas = 5;

    /// <summary>Lista notas com filtro por status e por número/cliente.</summary>
    /// <param name="status">Status desejado (opcional).</param>
    /// <param name="busca">Texto livre aplicado ao número e ao cliente (opcional).</param>
    /// <param name="pagina">Página desejada (base 1).</param>
    /// <param name="tamanhoPagina">Itens por página.</param>
    /// <param name="ct">Token de cancelamento da requisição.</param>
    /// <returns>Página de notas, da mais recente para a mais antiga.</returns>
    public async Task<PaginaDto<NotaFiscalDto>> ListarAsync(
        StatusNotaFiscal? status, string? busca, int? pagina, int? tamanhoPagina, CancellationToken ct)
    {
        var (paginaAtual, tamanho) = Validacao.NormalizarPaginacao(pagina, tamanhoPagina);

        var consulta = db.Notas.AsNoTracking().AsQueryable();

        if (status is not null)
        {
            consulta = consulta.Where(n => n.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = busca.Trim();
            var numero = int.TryParse(termo, out var valor) ? valor : (int?)null;

            consulta = consulta.Where(n =>
                (numero != null && n.Numero == numero) ||
                (n.Cliente != null && EF.Functions.Like(n.Cliente, $"%{termo}%")));
        }

        var total = await consulta.CountAsync(ct);

        var notas = await consulta
            .Include(n => n.Itens)
            .OrderByDescending(n => n.Numero)
            .Skip((paginaAtual - 1) * tamanho)
            .Take(tamanho)
            .ToListAsync(ct);

        return new PaginaDto<NotaFiscalDto>(notas.Select(Mapear).ToList(), total, paginaAtual, tamanho);
    }

    /// <summary>Obtém uma nota pelo identificador.</summary>
    /// <param name="id">Identificador da nota.</param>
    /// <param name="ct">Token de cancelamento da requisição.</param>
    /// <returns>A nota, ou <c>null</c> quando não existe.</returns>
    public async Task<NotaFiscalDto?> ObterAsync(Guid id, CancellationToken ct)
    {
        var nota = await db.Notas.AsNoTracking()
            .Include(n => n.Itens)
            .FirstOrDefaultAsync(n => n.Id == id, ct);

        return nota is null ? null : Mapear(nota);
    }

    /// <summary>Cria uma nota fiscal com status Aberta e o próximo número da sequência.</summary>
    /// <param name="request">Dados já validados da nota.</param>
    /// <param name="ct">Token de cancelamento da requisição.</param>
    /// <returns>A nota criada.</returns>
    /// <exception cref="RegraDeNegocioException">Quando algum produto informado não existe.</exception>
    /// <exception cref="EstoqueIndisponivelException">Quando o Estoque não pôde ser consultado.</exception>
    public async Task<NotaFiscalDto> CriarAsync(SalvarNotaFiscalRequest request, CancellationToken ct)
    {
        var itens = await MontarItensAsync(request.Itens!, ct);

        var nota = new NotaFiscal
        {
            Cliente = string.IsNullOrWhiteSpace(request.Cliente) ? null : request.Cliente.Trim(),
            Status = StatusNotaFiscal.Aberta,
            Itens = itens
        };

        await GravarComNumeracaoAsync(nota, ct);

        logger.LogInformation("Nota {Numero} criada com {Quantidade} item(ns)", nota.Numero, nota.Itens.Count);
        return Mapear(nota);
    }

    /// <summary>Atualiza uma nota que ainda está aberta.</summary>
    /// <param name="id">Identificador da nota.</param>
    /// <param name="request">Dados já validados da nota.</param>
    /// <param name="ct">Token de cancelamento da requisição.</param>
    /// <returns>A nota atualizada, ou <c>null</c> quando não existe.</returns>
    /// <exception cref="RegraDeNegocioException">Quando a nota não está aberta ou um produto não existe.</exception>
    public async Task<NotaFiscalDto?> AtualizarAsync(Guid id, SalvarNotaFiscalRequest request, CancellationToken ct)
    {
        var nota = await db.Notas.Include(n => n.Itens).FirstOrDefaultAsync(n => n.Id == id, ct);
        if (nota is null)
        {
            return null;
        }

        GarantirAberta(nota);

        var novosItens = await MontarItensAsync(request.Itens!, ct);

        db.ItensNota.RemoveRange(nota.Itens);
        nota.Itens.Clear();

        foreach (var novo in novosItens)
        {
            novo.NotaFiscalId = nota.Id;
            nota.Itens.Add(novo);
        }

        // Marcar a inserção explicitamente é necessário: como o Id do item já vem
        // preenchido pelo inicializador da entidade, o EF assume que a linha existe e
        // emitiria um UPDATE (que não afeta nenhuma linha) em vez de um INSERT.
        db.ItensNota.AddRange(novosItens);

        nota.Cliente = string.IsNullOrWhiteSpace(request.Cliente) ? null : request.Cliente.Trim();
        nota.Versao++;

        await db.SaveChangesAsync(ct);

        logger.LogInformation("Nota {Numero} atualizada com {Quantidade} item(ns)", nota.Numero, nota.Itens.Count);
        return Mapear(nota);
    }

    /// <summary>Exclui uma nota que ainda está aberta.</summary>
    /// <param name="id">Identificador da nota.</param>
    /// <param name="ct">Token de cancelamento da requisição.</param>
    /// <returns><c>true</c> quando a nota existia e foi excluída.</returns>
    /// <exception cref="RegraDeNegocioException">Quando a nota não está aberta.</exception>
    public async Task<bool> ExcluirAsync(Guid id, CancellationToken ct)
    {
        var nota = await db.Notas.Include(n => n.Itens).FirstOrDefaultAsync(n => n.Id == id, ct);
        if (nota is null)
        {
            return false;
        }

        GarantirAberta(nota);

        db.Notas.Remove(nota);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Nota {Numero} excluída", nota.Numero);
        return true;
    }

    /// <summary>Bloqueia alterações em notas que já foram impressas.</summary>
    /// <param name="nota">Nota a verificar.</param>
    /// <exception cref="RegraDeNegocioException">Quando a nota não está aberta.</exception>
    public static void GarantirAberta(NotaFiscal nota)
    {
        if (nota.Status != StatusNotaFiscal.Aberta)
        {
            throw RegraDeNegocioException.NotaNaoEstaAberta(nota.Numero, nota.Status.ToString());
        }
    }

    /// <summary>Converte a entidade em DTO de resposta.</summary>
    public static NotaFiscalDto Mapear(NotaFiscal nota) => new(
        nota.Id,
        nota.Numero,
        nota.Status,
        nota.Cliente,
        nota.CriadaEm,
        nota.ImpressaEm,
        nota.Itens.Sum(i => i.Quantidade),
        nota.Itens
            .OrderBy(i => i.ProdutoDescricao)
            .Select(i => new ItemNotaFiscalDto(i.Id, i.ProdutoId, i.ProdutoCodigo, i.ProdutoDescricao, i.Quantidade))
            .ToList());

    /// <summary>
    /// Monta os itens da nota consultando o catálogo do Estoque em uma única chamada.
    /// Linhas repetidas do mesmo produto são somadas, e o código/descrição são copiados
    /// para dentro da nota.
    /// </summary>
    private async Task<List<ItemNotaFiscal>> MontarItensAsync(
        IReadOnlyCollection<SalvarItemNotaRequest> solicitados, CancellationToken ct)
    {
        var quantidadePorProduto = solicitados
            .GroupBy(i => i.ProdutoId)
            .ToDictionary(g => g.Key, g => g.Sum(i => i.Quantidade));

        var produtos = await estoque.ObterProdutosAsync(quantidadePorProduto.Keys, ct);
        var porId = produtos.ToDictionary(p => p.Id);

        var faltantes = quantidadePorProduto.Keys.Where(id => !porId.ContainsKey(id)).ToArray();
        if (faltantes.Length > 0)
        {
            throw RegraDeNegocioException.ProdutoInexistente(faltantes);
        }

        return [.. quantidadePorProduto.Select(par => new ItemNotaFiscal
        {
            ProdutoId = par.Key,
            ProdutoCodigo = porId[par.Key].Codigo,
            ProdutoDescricao = porId[par.Key].Descricao,
            Quantidade = par.Value
        })];
    }

    /// <summary>
    /// Grava a nota reservando o próximo número da sequência dentro de uma transação.
    /// Se duas notas forem criadas ao mesmo tempo, o token de concorrência da sequência
    /// (ou o índice único do número) derruba a segunda, que é refeita com o número seguinte.
    /// </summary>
    private async Task GravarComNumeracaoAsync(NotaFiscal nota, CancellationToken ct)
    {
        for (var tentativa = 1; tentativa <= MaximoTentativas; tentativa++)
        {
            try
            {
                await using var transacao = await db.Database.BeginTransactionAsync(ct);

                var sequencia = await db.Sequencias.FirstOrDefaultAsync(s => s.Id == 1, ct);
                if (sequencia is null)
                {
                    sequencia = new SequenciaNotaFiscal { Id = 1, ProximoNumero = 1 };
                    db.Sequencias.Add(sequencia);
                }

                nota.Numero = sequencia.ProximoNumero;
                sequencia.ProximoNumero++;
                sequencia.Versao++;

                db.Notas.Add(nota);
                await db.SaveChangesAsync(ct);
                await transacao.CommitAsync(ct);
                return;
            }
            catch (Exception ex) when (ex is DbUpdateConcurrencyException or DbUpdateException)
            {
                db.ChangeTracker.Clear();

                logger.LogWarning(
                    "Disputa na numeração de nota (tentativa {Tentativa}/{Maximo}): {Mensagem}",
                    tentativa, MaximoTentativas, ex.Message);

                if (tentativa == MaximoTentativas)
                {
                    throw RegraDeNegocioException.ConflitoDeConcorrencia();
                }

                await Task.Delay(20 * tentativa, ct);
            }
        }
    }
}
