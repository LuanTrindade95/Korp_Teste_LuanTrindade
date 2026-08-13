using Estoque.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Estoque.Api.Tests;

/// <summary>
/// Sobe a API de Estoque em memória, apontando para um arquivo SQLite temporário e
/// exclusivo de cada classe de teste.
///
/// Usar arquivo (e não <c>:memory:</c>) é proposital: o banco em memória do SQLite vive
/// dentro de uma única conexão, o que serializaria as requisições e mascararia justamente
/// o comportamento que o teste de concorrência precisa observar.
/// </summary>
public sealed class EstoqueApiFactory : WebApplicationFactory<Program>
{
    private readonly string _arquivoBanco = Path.Combine(
        Path.GetTempPath(),
        $"estoque-testes-{Guid.NewGuid():N}.db");

    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<EstoqueDbContext>>();
            services.RemoveAll<EstoqueDbContext>();

            services.AddDbContext<EstoqueDbContext>(opcoes =>
                opcoes.UseSqlite($"Data Source={_arquivoBanco};Default Timeout=30"));
        });
    }

    /// <summary>Abre um escopo com acesso direto ao banco, para preparar cenários.</summary>
    /// <returns>Escopo que deve ser descartado pelo chamador.</returns>
    public IServiceScope CriarEscopo() => Services.CreateScope();

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (!disposing)
        {
            return;
        }

        // O arquivo pode continuar bloqueado por um instante após o host cair.
        foreach (var sufixo in new[] { "", "-wal", "-shm" })
        {
            var caminho = _arquivoBanco + sufixo;
            try
            {
                if (File.Exists(caminho))
                {
                    File.Delete(caminho);
                }
            }
            catch (IOException)
            {
                // Arquivo temporário; o sistema operacional cuida da limpeza depois.
            }
        }
    }
}

/// <summary>Atalhos de remoção de registros usados na configuração dos testes.</summary>
internal static class ServiceCollectionExtensions
{
    /// <summary>Remove todos os registros de um serviço da coleção.</summary>
    /// <typeparam name="T">Tipo do serviço a remover.</typeparam>
    /// <param name="services">Coleção de serviços.</param>
    public static void RemoveAll<T>(this IServiceCollection services)
    {
        var descritores = services.Where(d => d.ServiceType == typeof(T)).ToList();
        foreach (var descritor in descritores)
        {
            services.Remove(descritor);
        }
    }
}
