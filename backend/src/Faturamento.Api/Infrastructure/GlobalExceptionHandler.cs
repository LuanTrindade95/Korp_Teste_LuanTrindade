using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Faturamento.Api.Infrastructure;

/// <summary>
/// Handler global de exceções do Faturamento. Traduz falhas de negócio, indisponibilidade
/// do Estoque e erros inesperados em ProblemDetails com um <c>codigo</c> estável — é ele
/// que garante que o front-end sempre tenha uma mensagem exibível, inclusive quando o
/// outro microsserviço está fora do ar.
/// </summary>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var problema = exception switch
        {
            RegraDeNegocioException regra => CriarProblema(
                regra.StatusCode, "Regra de negócio violada", regra.Message, regra.Codigo, regra.Detalhes),

            EstoqueRecusouException recusa => CriarProblema(
                recusa.StatusCode, "Operação recusada pelo Estoque", recusa.Message, recusa.Codigo, recusa.Detalhes),

            EstoqueIndisponivelException indisponivel => CriarProblema(
                StatusCodes.Status503ServiceUnavailable, "Serviço de Estoque indisponível",
                indisponivel.Message, EstoqueIndisponivelException.Codigo,
                new Dictionary<string, object?> { ["servicoAfetado"] = "Estoque" }),

            OperationCanceledException when httpContext.RequestAborted.IsCancellationRequested => CriarProblema(
                StatusCodes.Status499ClientClosedRequest, "Requisição cancelada",
                "A requisição foi cancelada pelo cliente.", "REQUISICAO_CANCELADA"),

            _ => CriarProblema(
                StatusCodes.Status500InternalServerError, "Erro interno",
                "Ocorreu um erro inesperado no serviço de Faturamento.", "ERRO_INTERNO")
        };

        if (problema.Status >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Falha não tratada em {Metodo} {Caminho}",
                httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            logger.LogWarning("Requisição rejeitada em {Metodo} {Caminho}: {Mensagem}",
                httpContext.Request.Method, httpContext.Request.Path, exception.Message);
        }

        problema.Extensions["traceId"] = httpContext.TraceIdentifier;
        httpContext.Response.StatusCode = problema.Status ?? StatusCodes.Status500InternalServerError;
        await httpContext.Response.WriteAsJsonAsync(problema, cancellationToken);
        return true;
    }

    /// <summary>Monta o ProblemDetails com o código de erro e os detalhes adicionais.</summary>
    private static ProblemDetails CriarProblema(
        int status,
        string titulo,
        string detalhe,
        string codigo,
        IReadOnlyDictionary<string, object?>? extras = null)
    {
        var problema = new ProblemDetails
        {
            Status = status,
            Title = titulo,
            Detail = detalhe
        };

        if (extras is not null)
        {
            foreach (var (chave, valor) in extras)
            {
                problema.Extensions[chave] = valor;
            }
        }

        // Gravado por último de propósito: o código do erro é o contrato com o cliente
        // e nunca pode ser sobrescrito por um detalhe que use a mesma chave.
        problema.Extensions["codigo"] = codigo;

        return problema;
    }
}
