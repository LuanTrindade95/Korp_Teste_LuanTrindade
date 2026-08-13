import { Component, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { ErroApi } from '../core/models/comum';

/**
 * Estados não-felizes de uma listagem: carregando, erro e vazio.
 *
 * Existe para que as três telas de listagem tratem esses casos do mesmo jeito —
 * nenhuma delas fica só com a tabela e uma área em branco quando algo dá errado.
 */
@Component({
  selector: 'app-estado-lista',
  imports: [MatIconModule, MatButtonModule, MatProgressSpinnerModule],
  template: `
    @if (carregando()) {
      <div class="estado">
        <mat-spinner diameter="40" />
        <p>{{ mensagemCarregando() }}</p>
      </div>
    } @else if (erro(); as falha) {
      <div class="estado estado--erro">
        <mat-icon class="estado__icone">error_outline</mat-icon>
        <p class="estado__titulo">{{ falha.mensagem }}</p>
        <p class="estado__detalhe">Código: {{ falha.codigo }}</p>
        <button matButton="filled" type="button" (click)="tentarNovamente.emit()">
          <mat-icon>refresh</mat-icon>
          Tentar novamente
        </button>
      </div>
    } @else if (vazio()) {
      <div class="estado">
        <mat-icon class="estado__icone">inbox</mat-icon>
        <p class="estado__titulo">{{ mensagemVazio() }}</p>
        @if (dicaVazio()) {
          <p class="estado__detalhe">{{ dicaVazio() }}</p>
        }
      </div>
    }
  `,
  styles: `
    .estado {
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: 10px;
      padding: 48px 16px;
      text-align: center;
      color: var(--mat-sys-on-surface-variant);
    }

    .estado__icone {
      font-size: 44px;
      width: 44px;
      height: 44px;
      opacity: 0.6;
    }

    .estado__titulo {
      margin: 0;
      font-weight: 600;
      color: var(--mat-sys-on-surface);
    }

    .estado__detalhe {
      margin: 0;
      font-size: 0.875rem;
    }

    .estado--erro .estado__icone {
      color: var(--mat-sys-error);
      opacity: 1;
    }
  `,
})
export class EstadoLista {
  /** Indica que os dados estão sendo carregados. */
  readonly carregando = input(false);

  /** Erro ocorrido na última tentativa de carregamento, se houver. */
  readonly erro = input<ErroApi | null>(null);

  /** Indica que a busca terminou sem resultados. */
  readonly vazio = input(false);

  /** Texto exibido durante o carregamento. */
  readonly mensagemCarregando = input('Carregando...');

  /** Texto exibido quando não há resultados. */
  readonly mensagemVazio = input('Nenhum registro encontrado.');

  /** Texto auxiliar exibido abaixo da mensagem de lista vazia. */
  readonly dicaVazio = input('');

  /** Emitido quando o usuário pede uma nova tentativa após um erro. */
  readonly tentarNovamente = output<void>();
}
