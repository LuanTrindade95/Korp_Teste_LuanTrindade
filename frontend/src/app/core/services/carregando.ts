import { computed, Injectable, signal } from '@angular/core';

/**
 * Contador de requisições HTTP em andamento, usado pela barra de progresso global.
 *
 * É um contador (e não um booleano) para que várias chamadas simultâneas não desliguem o
 * indicador antes da hora.
 *
 * As atualizações são agendadas em microtask de propósito: o interceptor dispara no meio
 * do ciclo de detecção de mudanças (quando o `ngOnInit` da rota faz a primeira chamada),
 * e a barra de progresso do componente raiz já foi verificada nesse ponto. Escrever o
 * signal na hora provocaria `NG0100 ExpressionChangedAfterItHasBeenChecked`; adiando para
 * o fim do ciclo, o Angular processa a mudança num novo ciclo, como deve ser. A ordem das
 * operações é preservada, porque microtasks são executadas em FIFO.
 */
@Injectable({ providedIn: 'root' })
export class CarregandoService {
  private readonly pendentes = signal(0);

  /** Indica se há ao menos uma requisição em andamento. */
  readonly ativo = computed(() => this.pendentes() > 0);

  /** Registra o início de uma requisição. */
  iniciar(): void {
    queueMicrotask(() => this.pendentes.update((total) => total + 1));
  }

  /** Registra o fim de uma requisição. */
  finalizar(): void {
    queueMicrotask(() => this.pendentes.update((total) => Math.max(0, total - 1)));
  }
}
