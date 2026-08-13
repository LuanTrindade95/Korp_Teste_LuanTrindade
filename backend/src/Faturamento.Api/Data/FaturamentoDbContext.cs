using Faturamento.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Faturamento.Api.Data;

/// <summary>
/// Contexto EF Core do serviço de Faturamento. Banco próprio, separado do Estoque:
/// a comunicação entre os dois microsserviços é exclusivamente HTTP.
/// </summary>
public class FaturamentoDbContext(DbContextOptions<FaturamentoDbContext> options) : DbContext(options)
{
    /// <summary>Notas fiscais emitidas.</summary>
    public DbSet<NotaFiscal> Notas => Set<NotaFiscal>();

    /// <summary>Itens das notas fiscais.</summary>
    public DbSet<ItemNotaFiscal> ItensNota => Set<ItemNotaFiscal>();

    /// <summary>Controle da numeração sequencial.</summary>
    public DbSet<SequenciaNotaFiscal> Sequencias => Set<SequenciaNotaFiscal>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<NotaFiscal>(e =>
        {
            e.ToTable("NotasFiscais");
            e.HasKey(n => n.Id);
            e.Property(n => n.Numero).IsRequired();
            e.Property(n => n.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            e.Property(n => n.Cliente).HasMaxLength(160);
            e.Property(n => n.Versao).IsConcurrencyToken();

            e.HasIndex(n => n.Numero).IsUnique();
            e.HasIndex(n => n.Status);

            e.HasMany(n => n.Itens)
             .WithOne(i => i.Nota!)
             .HasForeignKey(i => i.NotaFiscalId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ItemNotaFiscal>(e =>
        {
            e.ToTable("ItensNotaFiscal");
            e.HasKey(i => i.Id);
            e.Property(i => i.ProdutoCodigo).IsRequired().HasMaxLength(30);
            e.Property(i => i.ProdutoDescricao).IsRequired().HasMaxLength(160);
            e.Property(i => i.Quantidade).IsRequired();
            e.HasIndex(i => i.ProdutoId);
        });

        modelBuilder.Entity<SequenciaNotaFiscal>(e =>
        {
            e.ToTable("SequenciaNotaFiscal");
            e.HasKey(s => s.Id);
            e.Property(s => s.Id).ValueGeneratedNever();
            e.Property(s => s.Versao).IsConcurrencyToken();
        });
    }
}
