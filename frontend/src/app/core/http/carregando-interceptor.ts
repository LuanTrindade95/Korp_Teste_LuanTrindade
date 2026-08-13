import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { finalize } from 'rxjs';
import { CarregandoService } from '../services/carregando';

/**
 * Alimenta a barra de progresso global do topo da aplicação contando as requisições
 * em andamento. O `finalize` garante que o contador seja devolvido tanto no sucesso
 * quanto no erro ou no cancelamento da requisição.
 */
export const carregandoInterceptor: HttpInterceptorFn = (requisicao, proximo) => {
  const carregando = inject(CarregandoService);
  carregando.iniciar();

  return proximo(requisicao).pipe(finalize(() => carregando.finalizar()));
};
