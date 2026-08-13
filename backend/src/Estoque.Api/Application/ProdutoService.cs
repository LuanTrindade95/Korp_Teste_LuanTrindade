using Estoque.Api.Contracts;
using Estoque.Api.Data;
using Estoque.Api.Domain;
using Estoque.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Estoque.Api.Application;

/// <summary>
/// Regras de cadastro de produtos. Toda a consulta é escrita em LINQ sobre o
/// <see cref="EstoqueDbContext"/> e traduzida para SQL pelo EF Core — a projeção acontece
/// no banco, então a listagem nunca materializa a entidade inteira sem necessidade.
/// </summary>
public sealed class ProdutoService(EstoqueDbContext db, ILogger<ProdutoService> logger)
{
    /// <summary>Lista produtos com filtro por código/descrição e paginação.</summary>
    /// <param name="busca">Texto livre aplicado a código e descrição (opcional).</param>
    /// <param name="pagina">Página desejada (base 1).</param>
    /// <param name="tamanhoPagina">Itens por página.</param>
    /// <param name="ct">Token de cancelamento da requisição.</param>
    /// <returns>Página de produtos ordenada por descrição.</returns>
    public async Task<PaginaDto<ProdutoDto>> ListarAsync(
        string? busca, int? pagina, int? tamanhoPagina, CancellationToken ct)
    {
        var (paginaAtual, tamanho) = Validacao.NormalizarPaginacao(pagina, tamanhoPagina);

        var consulta = db.Produtos.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = busca.Trim();
            consulta = consulta.Where(p =>
                EF.Functions.Like(p.Codigo, $"%{termo}%") ||
                EF.Functions.Like(p.Descricao, $"%{termo}%"));
        }

        var total = await consulta.CountAsync(ct);

        var itens = await consulta
            .OrderBy(p => p.Descricao)
            .ThenBy(p => p.Codigo)
            .Skip((paginaAtual - 1) * tamanho)
            .Take(tamanho)
            .Select(p => new ProdutoDto(p.Id, p.Codigo, p.Descricao, p.Saldo, p.Versao, p.CriadoEm, p.AtualizadoEm))
            .ToListAsync(ct);

        return new PaginaDto<ProdutoDto>(itens, total, paginaAtual, tamanho);
    }

    /// <summary>Obtém um produto pelo identificador.</summary>
    /// <param name="id">Identificador do produto.</param>
    /// <param name="ct">Token de cancelamento da requisição.</param>
    /// <returns>O produto, ou <c>null</c> quando não existe.</returns>
    public Task<ProdutoDto?> ObterAsync(Guid id, CancellationToken ct) =>
        db.Produtos.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new ProdutoDto(p.Id, p.Codigo, p.Descricao, p.Saldo, p.Versao, p.CriadoEm, p.AtualizadoEm))
            .FirstOrDefaultAsync(ct);

    /// <summary>
    /// Obtém vários produtos em uma única consulta. Usado pelo Faturamento para validar os
    /// itens de uma nota sem disparar uma requisição por item.
    /// </summary>
    /// <param name="ids">Identificadores desejados (no máximo 200 por chamada).</param>
    /// <param name="ct">Token de cancelamento da requisição.</param>
    /// <returns>Os produtos encontrados. Ids inexistentes simplesmente não voltam na lista.</returns>
    public async Task<IReadOnlyList<ProdutoDto>> ObterPorIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var idsUnicos = ids.Distinct().Take(200).ToArray();

        return await db.Produtos.AsNoTracking()
            .Where(p => idsUnicos.Contains(p.Id))
            .OrderBy(p => p.Descricao)
            .Select(p => new ProdutoDto(p.Id, p.Codigo, p.Descricao, p.Saldo, p.Versao, p.CriadoEm, p.AtualizadoEm))
            .ToListAsync(ct);
    }

    /// <summary>Cadastra um novo produto.</summary>
    /// <param name="request">Dados já validados do produto.</param>
    /// <param name="ct">Token de cancelamento da requisição.</param>
    /// <returns>O produto criado.</returns>
    /// <exception cref="RegraDeNegocioException">Quando o código já está em uso.</exception>
    public async Task<ProdutoDto> CriarAsync(SalvarProdutoRequest request, CancellationToken ct)
    {
        var codigo = request.Codigo!.Trim();

        if (await db.Produtos.AnyAsync(p => p.Codigo == codigo, ct))
        {
            throw RegraDeNegocioException.CodigoDuplicado(codigo);
        }

        var produto = new Produto
        {
            Codigo = codigo,
            Descricao = request.Descricao!.Trim(),
            Saldo = request.Saldo!.Value
        };

        db.Produtos.Add(produto);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Produto {Codigo} criado com saldo {Saldo}", produto.Codigo, produto.Saldo);
        return Mapear(produto);
    }

    /// <summary>Atualiza um produto existente.</summary>
    /// <param name="id">Identificador do produto.</param>
    /// <param name="request">Dados já validados do produto.</param>
    /// <param name="ct">Token de cancelamento da requisição.</param>
    /// <returns>O produto atualizado, ou <c>null</c> quando não existe.</returns>
    /// <exception cref="RegraDeNegocioException">Quando o código já pertence a outro produto.</exception>
    public async Task<ProdutoDto?> AtualizarAsync(Guid id, SalvarProdutoRequest request, CancellationToken ct)
    {
        var produto = await db.Produtos.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (produto is null)
        {
            return null;
        }

        var codigo = request.Codigo!.Trim();

        if (await db.Produtos.AnyAsync(p => p.Codigo == codigo && p.Id != id, ct))
        {
            throw RegraDeNegocioException.CodigoDuplicado(codigo);
        }

        produto.Codigo = codigo;
        produto.Descricao = request.Descricao!.Trim();
        produto.Saldo = request.Saldo!.Value;
        produto.Versao++;
        produto.AtualizadoEm = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);

        logger.LogInformation("Produto {Codigo} atualizado (saldo {Saldo})", produto.Codigo, produto.Saldo);
        return Mapear(produto);
    }

    /// <summary>Exclui um produto.</summary>
    /// <param name="id">Identificador do produto.</param>
    /// <param name="ct">Token de cancelamento da requisição.</param>
    /// <returns><c>true</c> quando o produto existia e foi excluído.</returns>
    public async Task<bool> ExcluirAsync(Guid id, CancellationToken ct)
    {
        var produto = await db.Produtos.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (produto is null)
        {
            return false;
        }

        db.Produtos.Remove(produto);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Produto {Codigo} excluído", produto.Codigo);
        return true;
    }

    /// <summary>Converte a entidade em DTO de resposta.</summary>
    private static ProdutoDto Mapear(Produto p) =>
        new(p.Id, p.Codigo, p.Descricao, p.Saldo, p.Versao, p.CriadoEm, p.AtualizadoEm);
}
