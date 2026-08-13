using Estoque.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Estoque.Api.Data;

/// <summary>
/// Contexto EF Core do serviço de Estoque. Cada microsserviço tem o seu próprio banco:
/// o Faturamento não enxerga estas tabelas e só conversa com o Estoque via HTTP.
/// </summary>
public class EstoqueDbContext(DbContextOptions<EstoqueDbContext> options) : DbContext(options)
{
    /// <summary>Catálogo de produtos e seus saldos.</summary>
    public DbSet<Produto> Produtos => Set<Produto>();

    /// <summary>Razão de movimentações aplicadas (também usado para idempotência).</summary>
    public DbSet<MovimentoEstoque> Movimentos => Set<MovimentoEstoque>();

    /// <summary>Itens das movimentações.</summary>
    public DbSet<MovimentoEstoqueItem> MovimentoItens => Set<MovimentoEstoqueItem>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Produto>(e =>
        {
            e.ToTable("Produtos");
            e.HasKey(p => p.Id);
            e.Property(p => p.Codigo).IsRequired().HasMaxLength(30);
            e.Property(p => p.Descricao).IsRequired().HasMaxLength(160);
            e.Property(p => p.Saldo).IsRequired();

            // Concorrência otimista: o SQLite não tem "rowversion", então usamos um inteiro
            // marcado como token. O EF passa o valor original no WHERE do UPDATE e, se outra
            // transação já alterou a linha, nenhuma linha é afetada e o EF lança
            // DbUpdateConcurrencyException — que o serviço trata com retry.
            e.Property(p => p.Versao).IsConcurrencyToken();

            e.HasIndex(p => p.Codigo).IsUnique();
            e.HasIndex(p => p.Descricao);
        });

        modelBuilder.Entity<MovimentoEstoque>(e =>
        {
            e.ToTable("MovimentosEstoque");
            e.HasKey(m => m.Id);
            e.Property(m => m.ChaveIdempotencia).IsRequired().HasMaxLength(120);
            e.Property(m => m.Origem).IsRequired().HasMaxLength(60);
            e.Property(m => m.ReferenciaExterna).HasMaxLength(120);
            e.Property(m => m.Tipo).HasConversion<string>().HasMaxLength(20);

            // Índice único = garantia de idempotência no nível do banco, não só na aplicação.
            e.HasIndex(m => m.ChaveIdempotencia).IsUnique();

            e.HasMany(m => m.Itens)
             .WithOne(i => i.Movimento!)
             .HasForeignKey(i => i.MovimentoEstoqueId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<MovimentoEstoqueItem>(e =>
        {
            e.ToTable("MovimentoEstoqueItens");
            e.HasKey(i => i.Id);
            e.Property(i => i.ProdutoCodigo).IsRequired().HasMaxLength(30);
            e.Property(i => i.ProdutoDescricao).IsRequired().HasMaxLength(160);
            e.HasIndex(i => i.ProdutoId);
        });
    }
}
