using Faturamento.Api.Data;
using Faturamento.Api.Integracao;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Faturamento.Api.Tests;

/// <summary>
/// Sobe a API de Faturamento em memória, com banco SQLite temporário e o serviço de
/// Estoque substituído por <see cref="EstoqueStubHandler"/>.
/// </summary>
public sealed class FaturamentoApiFactory : WebApplicationFactory<Program>
{
    private readonly string _arquivoBanco = Path.Combine(
        Path.GetTempPath(),
        $"faturamento-testes-{Guid.NewGuid():N}.db");

    /// <summary>Estoque simulado usado por esta instância da API.</summary>
    public EstoqueStubHandler Estoque { get; } = new();

    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        // Política de resiliência acelerada: mesma forma, tempos curtos, e o circuito
        // praticamente desligado para que um teste não contamine o seguinte.
        builder.UseSetting("Estoque:MaximoTentativas", "2");
        builder.UseSetting("Estoque:AtrasoEntreTentativasMs", "10");
        builder.UseSetting("Estoque:TimeoutPorTentativaSegundos", "5");
        builder.UseSetting("Estoque:TimeoutTotalSegundos", "20");
        builder.UseSetting("Estoque:MinimoChamadasCircuito", "1000");

        // O atraso existe só para o indicador de processamento aparecer na tela.
        builder.UseSetting("Impressao:AtrasoSimuladoMs", "0");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<FaturamentoDbContext>>();
            services.RemoveAll<FaturamentoDbContext>();

            services.AddDbContext<FaturamentoDbContext>(opcoes =>
                opcoes.UseSqlite($"Data Source={_arquivoBanco};Default Timeout=30"));

            // Mantém o pipeline de resiliência configurado no Program e troca apenas o
            // handler final — o retry e o circuit breaker continuam sendo exercitados.
            services.AddHttpClient<EstoqueClient>().ConfigurePrimaryHttpMessageHandler(() => Estoque);
            services.AddHttpClient(EstoqueClient.ClienteHealthCheck)
                .ConfigurePrimaryHttpMessageHandler(() => Estoque);
        });
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (!disposing)
        {
            return;
        }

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
