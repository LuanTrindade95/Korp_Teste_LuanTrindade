using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Estoque.Api.Infrastructure;

/// <summary>
/// Handler global de exceções. Toda falha não tratada vira um ProblemDetails
/// (RFC 7807) com um <c>codigo</c> estável e o <c>traceId</c> da requisição — o front-end
/// nunca recebe stack trace e sempre tem uma mensagem exibível.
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

            OperationCanceledException when httpContext.RequestAborted.IsCancellationRequested => CriarProblema(
                StatusCodes.Status499ClientClosedRequest, "Requisição cancelada",
                "A requisição foi cancelada pelo cliente.", "REQUISICAO_CANCELADA"),

            _ => CriarProblema(
                StatusCodes.Status500InternalServerError, "Erro interno",
                "Ocorreu um erro inesperado no serviço de Estoque.", "ERRO_INTERNO")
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
