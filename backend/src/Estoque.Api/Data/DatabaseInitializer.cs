using Estoque.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Estoque.Api.Data;

/// <summary>
/// Prepara o banco físico no start do serviço: aplica as migrations, liga o modo WAL do
/// SQLite (leituras não bloqueiam escritas, o que importa para o teste de concorrência) e
/// cria uma carga inicial de produtos apenas quando o catálogo está vazio.
/// </summary>
public static class DatabaseInitializer
{
    /// <summary>Aplica migrations e a carga inicial.</summary>
    /// <param name="provedor">Provedor de serviços da aplicação.</param>
    /// <param name="ct">Token de cancelamento.</param>
    public static async Task InicializarAsync(IServiceProvider provedor, CancellationToken ct = default)
    {
        using var escopo = provedor.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<EstoqueDbContext>();
        var logger = escopo.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseInitializer));

        await db.Database.MigrateAsync(ct);
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", ct);

        if (await db.Produtos.AnyAsync(ct))
        {
            return;
        }

        db.Produtos.AddRange(
            new Produto { Codigo = "P-001", Descricao = "Teclado mecânico ABNT2", Saldo = 25 },
            new Produto { Codigo = "P-002", Descricao = "Mouse óptico sem fio", Saldo = 40 },
            new Produto { Codigo = "P-003", Descricao = "Monitor 24\" Full HD", Saldo = 10 },
            new Produto { Codigo = "P-004", Descricao = "Headset com microfone", Saldo = 8 },
            new Produto { Codigo = "P-005", Descricao = "Webcam 1080p", Saldo = 1 });

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Carga inicial de produtos aplicada ao banco de Estoque");
    }
}
