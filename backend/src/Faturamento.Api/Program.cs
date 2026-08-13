using System.Text.Json.Serialization;
using Faturamento.Api.Application;
using Faturamento.Api.Data;
using Faturamento.Api.Endpoints;
using Faturamento.Api.Infrastructure;
using Faturamento.Api.Integracao;
using Microsoft.EntityFrameworkCore;
using Polly;

var builder = WebApplication.CreateBuilder(args);

const string PoliticaCors = "Frontend";

// ---------------------------------------------------------------------------
// Persistência: banco SQLite próprio, independente do banco do Estoque.
// ---------------------------------------------------------------------------
builder.Services.AddDbContext<FaturamentoDbContext>(opcoes =>
{
    var conexao = ResolverConexaoSqlite(
        builder.Configuration.GetConnectionString("Faturamento") ?? "Data Source=Data/faturamento.db",
        builder.Environment.ContentRootPath);

    opcoes.UseSqlite(conexao);
});

// ---------------------------------------------------------------------------
// Integração resiliente com o microsserviço de Estoque.
// ---------------------------------------------------------------------------
builder.Services.Configure<EstoqueOptions>(builder.Configuration.GetSection(EstoqueOptions.Secao));
builder.Services.Configure<ImpressaoOptions>(builder.Configuration.GetSection(ImpressaoOptions.Secao));

var opcoesEstoque = builder.Configuration.GetSection(EstoqueOptions.Secao).Get<EstoqueOptions>() ?? new EstoqueOptions();

builder.Services
    .AddHttpClient<EstoqueClient>(cliente =>
    {
        cliente.BaseAddress = new Uri(opcoesEstoque.BaseUrl);
        // Folga sobre o timeout total da política: quem deve interromper a chamada é o
        // Polly (com uma exceção que sabemos traduzir), não o HttpClient.
        cliente.Timeout = TimeSpan.FromSeconds(opcoesEstoque.TimeoutTotalSegundos + 15);
    })
    // A ordem das estratégias define o aninhamento: a primeira é a mais externa.
    // Timeout total -> retry -> circuit breaker -> timeout por tentativa.
    .AddResilienceHandler("estoque", pipeline =>
    {
        pipeline.AddTimeout(TimeSpan.FromSeconds(opcoesEstoque.TimeoutTotalSegundos));

        pipeline.AddRetry(new Microsoft.Extensions.Http.Resilience.HttpRetryStrategyOptions
        {
            // O ShouldHandle padrão cobre 5xx, 408 e falhas de rede/timeout — e,
            // deliberadamente, NÃO cobre 4xx: "saldo insuficiente" é resposta final,
            // repetir a chamada só geraria carga inútil.
            MaxRetryAttempts = opcoesEstoque.MaximoTentativas,
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true,
            Delay = TimeSpan.FromMilliseconds(opcoesEstoque.AtrasoEntreTentativasMs)
        });

        pipeline.AddCircuitBreaker(new Microsoft.Extensions.Http.Resilience.HttpCircuitBreakerStrategyOptions
        {
            // Com o Estoque fora do ar, o circuito abre e para de bater na porta fechada;
            // depois da pausa ele deixa passar uma chamada de teste para se recuperar sozinho.
            FailureRatio = opcoesEstoque.ProporcaoFalhaCircuito,
            MinimumThroughput = opcoesEstoque.MinimoChamadasCircuito,
            SamplingDuration = TimeSpan.FromSeconds(opcoesEstoque.JanelaCircuitoSegundos),
            BreakDuration = TimeSpan.FromSeconds(opcoesEstoque.PausaCircuitoSegundos)
        });

        pipeline.AddTimeout(TimeSpan.FromSeconds(opcoesEstoque.TimeoutPorTentativaSegundos));
    });

// Cliente separado, sem resiliência: o health check precisa da resposta imediata e não
// deve alimentar o circuit breaker das chamadas de negócio.
builder.Services.AddHttpClient(EstoqueClient.ClienteHealthCheck, cliente =>
{
    cliente.BaseAddress = new Uri(opcoesEstoque.BaseUrl);
    cliente.Timeout = TimeSpan.FromSeconds(5);
});

// ---------------------------------------------------------------------------
// Serviços de aplicação e infraestrutura.
// ---------------------------------------------------------------------------
builder.Services.AddScoped<NotaFiscalService>();
builder.Services.AddScoped<ImpressaoService>();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.ConfigureHttpJsonOptions(opcoes =>
    opcoes.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(opcoes => opcoes.SwaggerDoc("v1", new()
{
    Title = "Faturamento API",
    Version = "v1",
    Description = "Microsserviço de emissão e impressão de notas fiscais."
}));

var origensPermitidas = builder.Configuration.GetSection("Cors:Origens").Get<string[]>()
    ?? ["http://localhost:4200"];

builder.Services.AddCors(opcoes => opcoes.AddPolicy(PoliticaCors, politica => politica
    .WithOrigins(origensPermitidas)
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

app.UseExceptionHandler();
app.UseRouting();
app.UseCors(PoliticaCors);

app.UseSwagger();
app.UseSwaggerUI(opcoes =>
{
    opcoes.SwaggerEndpoint("/swagger/v1/swagger.json", "Faturamento API v1");
    opcoes.DocumentTitle = "Faturamento API";
});

app.MapNotasEndpoints();
app.MapDiagnosticoEndpoints();

await DatabaseInitializer.InicializarAsync(app.Services);

app.Run();

// Resolve o caminho do arquivo SQLite a partir da raiz do projeto (e não do diretório de
// trabalho do processo), garantindo que o banco fique sempre no mesmo lugar.
static string ResolverConexaoSqlite(string conexao, string raiz)
{
    var construtor = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(conexao);

    if (!Path.IsPathRooted(construtor.DataSource))
    {
        construtor.DataSource = Path.Combine(raiz, construtor.DataSource);
    }

    var pasta = Path.GetDirectoryName(construtor.DataSource);
    if (!string.IsNullOrEmpty(pasta))
    {
        Directory.CreateDirectory(pasta);
    }

    construtor.DefaultTimeout = 30;

    return construtor.ToString();
}

/// <summary>Exposto para permitir testes de integração com <c>WebApplicationFactory</c>.</summary>
public partial class Program;
