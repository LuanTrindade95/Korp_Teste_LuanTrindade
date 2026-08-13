import { Component, Input, OnChanges } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { StatusNotaFiscal } from '../core/models/nota-fiscal';

/**
 * Selo visual do status de uma nota fiscal.
 *
 * Usa `@Input()` clássico (e não `input()` signal) de propósito: a derivação do rótulo,
 * do ícone e da cor acontece em `ngOnChanges`, que só é disparado por inputs decorados.
 * Assim o cálculo roda uma vez por mudança de valor, e não a cada ciclo de detecção.
 */
@Component({
  selector: 'app-status-nota-chip',
  imports: [MatIconModule],
  template: `
    <span class="chip" [class]="'chip--' + classe">
      <mat-icon class="chip__icone">{{ icone }}</mat-icon>
      {{ rotulo }}
    </span>
  `,
  styles: `
    .chip {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      padding: 4px 12px 4px 8px;
      border-radius: 999px;
      font-size: 0.8125rem;
      font-weight: 600;
      white-space: nowrap;
    }

    .chip__icone {
      font-size: 18px;
      width: 18px;
      height: 18px;
    }

    .chip--aberta {
      background: var(--mat-sys-tertiary-container);
      color: var(--mat-sys-on-tertiary-container);
    }

    .chip--fechada {
      background: var(--mat-sys-secondary-container);
      color: var(--mat-sys-on-secondary-container);
    }
  `,
})
export class StatusNotaChip implements OnChanges {
  /** Status da nota a ser representado. */
  @Input({ required: true }) status!: StatusNotaFiscal;

  /** Ícone Material correspondente ao status. */
  protected icone = 'drafts';

  /** Texto exibido no selo. */
  protected rotulo = 'Aberta';

  /** Sufixo da classe CSS que define as cores do selo. */
  protected classe = 'aberta';

  /** @inheritdoc */
  ngOnChanges(): void {
    const fechada = this.status === 'Fechada';
    this.icone = fechada ? 'task_alt' : 'drafts';
    this.rotulo = fechada ? 'Fechada' : 'Aberta';
    this.classe = fechada ? 'fechada' : 'aberta';
  }
}
