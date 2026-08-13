using System.Text.Json.Serialization;
using Estoque.Api.Application;
using Estoque.Api.Data;
using Estoque.Api.Endpoints;
using Estoque.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

const string PoliticaCors = "Frontend";

// ---------------------------------------------------------------------------
// Persistência: SQLite físico, um banco por microsserviço.
// ---------------------------------------------------------------------------
builder.Services.AddDbContext<EstoqueDbContext>(opcoes =>
{
    var conexao = ResolverConexaoSqlite(
        builder.Configuration.GetConnectionString("Estoque") ?? "Data Source=Data/estoque.db",
        builder.Environment.ContentRootPath);

    opcoes.UseSqlite(conexao);
});

// ---------------------------------------------------------------------------
// Serviços de aplicação e infraestrutura.
// ---------------------------------------------------------------------------
builder.Services.AddScoped<ProdutoService>();
builder.Services.AddScoped<MovimentacaoEstoqueService>();
builder.Services.AddSingleton<ChaosState>();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.ConfigureHttpJsonOptions(opcoes =>
    opcoes.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(opcoes => opcoes.SwaggerDoc("v1", new()
{
    Title = "Estoque API",
    Version = "v1",
    Description = "Microsserviço de controle de produtos e saldos."
}));

var origensPermitidas = builder.Configuration.GetSection("Cors:Origens").Get<string[]>()
    ?? ["http://localhost:4200"];

builder.Services.AddCors(opcoes => opcoes.AddPolicy(PoliticaCors, politica => politica
    .WithOrigins(origensPermitidas)
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

// ---------------------------------------------------------------------------
// Pipeline. A ordem importa: o CORS entra antes da falha simulada para que o
// navegador consiga ler o corpo do 503 em vez de receber um erro de CORS.
// ---------------------------------------------------------------------------
app.UseExceptionHandler();
app.UseRouting();
app.UseCors(PoliticaCors);
app.UseMiddleware<ChaosMiddleware>();

app.UseSwagger();
app.UseSwaggerUI(opcoes =>
{
    opcoes.SwaggerEndpoint("/swagger/v1/swagger.json", "Estoque API v1");
    opcoes.DocumentTitle = "Estoque API";
});

app.MapGet("/health", async (EstoqueDbContext db, CancellationToken ct) =>
{
    var bancoAcessivel = await db.Database.CanConnectAsync(ct);

    return bancoAcessivel
        ? Results.Ok(new { servico = "Estoque", status = "Saudavel", verificadoEm = DateTime.UtcNow })
        : Results.Problem(
            title: "Serviço degradado",
            detail: "O banco de dados do Estoque não está acessível.",
            statusCode: StatusCodes.Status503ServiceUnavailable,
            extensions: new Dictionary<string, object?> { ["codigo"] = "BANCO_INDISPONIVEL" });
})
.WithTags("Diagnóstico")
.WithSummary("Verifica se o serviço de Estoque está saudável.");

app.MapProdutosEndpoints();
app.MapEstoqueEndpoints();
app.MapDiagnosticoEndpoints();

await DatabaseInitializer.InicializarAsync(app.Services);

app.Run();

// Garante que o caminho do arquivo SQLite seja resolvido a partir da raiz do projeto, e
// não do diretório de trabalho do processo — assim o banco fica sempre no mesmo lugar,
// independentemente de como o serviço foi iniciado.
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

    // Espera até 30s por um lock de escrita em vez de falhar de imediato: o SQLite
    // serializa escritas, e o teste de concorrência dispara requisições simultâneas.
    construtor.DefaultTimeout = 30;

    return construtor.ToString();
}

/// <summary>Exposto para permitir testes de integração com <c>WebApplicationFactory</c>.</summary>
public partial class Program;
