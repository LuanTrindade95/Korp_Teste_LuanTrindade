import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { catchError, throwError } from 'rxjs';
import { ErroApi, ItemSemSaldo } from '../models/comum';

/**
 * Traduz qualquer falha HTTP no formato `ErroApi`, com uma mensagem já pronta para
 * exibição. Concentrar isso aqui evita que cada tela tenha que interpretar
 * ProblemDetails, erros de validação e falhas de rede por conta própria.
 */
export const erroInterceptor: HttpInterceptorFn = (requisicao, proximo) =>
  proximo(requisicao).pipe(
    catchError((resposta: HttpErrorResponse) => throwError(() => normalizar(resposta))),
  );

/** Converte a resposta de erro do Angular em um `ErroApi`. */
function normalizar(resposta: HttpErrorResponse): ErroApi {
  // status 0 = a requisição nem chegou ao servidor (serviço fora do ar, CORS, rede).
  if (resposta.status === 0) {
    return {
      codigo: 'SERVICO_INACESSIVEL',
      mensagem:
        'Não foi possível se comunicar com o servidor. Verifique se os serviços de Estoque e Faturamento estão no ar.',
      status: 0,
      recuperavel: true,
    };
  }

  const corpo = resposta.error ?? {};
  const codigo: string = corpo.codigo ?? codigoPadrao(resposta.status);

  return {
    codigo,
    mensagem: extrairMensagem(corpo, resposta.status),
    status: resposta.status,
    camposInvalidos: corpo.errors ?? undefined,
    itensSemSaldo: codigo === 'SALDO_INSUFICIENTE' ? (corpo.itens as ItemSemSaldo[]) : undefined,
    // 503/504 e 5xx costumam ser transitórios; 4xx significa que repetir daria no mesmo.
    recuperavel: resposta.status >= 500,
  };
}

/** Monta a mensagem exibível a partir do corpo do erro. */
function extrairMensagem(corpo: Record<string, unknown>, status: number): string {
  const erros = corpo['errors'] as Record<string, string[]> | undefined;
  if (erros) {
    const primeira = Object.values(erros).flat()[0];
    if (primeira) {
      return primeira;
    }
  }

  const detalhe = corpo['detail'] as string | undefined;
  if (detalhe) {
    return detalhe;
  }

  const titulo = corpo['title'] as string | undefined;
  if (titulo) {
    return titulo;
  }

  return mensagemPadrao(status);
}

/** Código de erro genérico por faixa de status. */
function codigoPadrao(status: number): string {
  if (status === 404) return 'NAO_ENCONTRADO';
  if (status >= 500) return 'ERRO_SERVIDOR';
  return 'REQUISICAO_INVALIDA';
}

/** Mensagem genérica por faixa de status, usada quando o corpo não traz nada legível. */
function mensagemPadrao(status: number): string {
  if (status === 404) return 'O registro solicitado não foi encontrado.';
  if (status === 409) return 'A operação conflita com o estado atual do registro.';
  if (status >= 500) return 'O serviço está indisponível no momento. Tente novamente em instantes.';
  return 'Não foi possível concluir a operação.';
}
