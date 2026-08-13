import { computed, Injectable, signal } from '@angular/core';

/**
 * Contador de requisições HTTP em andamento. É um contador (e não um booleano) para
 * que várias chamadas simultâneas não desliguem o indicador antes da hora.
 */
@Injectable({ providedIn: 'root' })
export class CarregandoService {
  private readonly pendentes = signal(0);

  /** Indica se há ao menos uma requisição em andamento. */
  readonly ativo = computed(() => this.pendentes() > 0);

  /** Registra o início de uma requisição. */
  iniciar(): void {
    this.pendentes.update((total) => total + 1);
  }

  /** Registra o fim de uma requisição. */
  finalizar(): void {
    this.pendentes.update((total) => Math.max(0, total - 1));
  }
}
