using Faturamento.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Faturamento.Api.Data;

/// <summary>
/// Prepara o banco físico do Faturamento no start: aplica as migrations, liga o modo WAL do
/// SQLite e garante que a linha de controle da numeração exista.
/// </summary>
public static class DatabaseInitializer
{
    /// <summary>Aplica migrations e o estado inicial obrigatório.</summary>
    /// <param name="provedor">Provedor de serviços da aplicação.</param>
    /// <param name="ct">Token de cancelamento.</param>
    public static async Task InicializarAsync(IServiceProvider provedor, CancellationToken ct = default)
    {
        using var escopo = provedor.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<FaturamentoDbContext>();

        await db.Database.MigrateAsync(ct);
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", ct);

        if (!await db.Sequencias.AnyAsync(s => s.Id == 1, ct))
        {
            db.Sequencias.Add(new SequenciaNotaFiscal { Id = 1, ProximoNumero = 1 });
            await db.SaveChangesAsync(ct);
        }
    }
}
