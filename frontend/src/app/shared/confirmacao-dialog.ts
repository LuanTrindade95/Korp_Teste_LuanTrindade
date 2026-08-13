import { Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';

/** Dados exibidos pelo diálogo de confirmação. */
export interface DadosConfirmacao {
  titulo: string;
  mensagem: string;
  textoConfirmar?: string;
  destrutivo?: boolean;
}

/** Diálogo genérico de confirmação usado antes de ações irreversíveis. */
@Component({
  selector: 'app-confirmacao-dialog',
  imports: [MatDialogModule, MatButtonModule],
  template: `
    <h2 mat-dialog-title>{{ dados.titulo }}</h2>
    <mat-dialog-content>
      <p>{{ dados.mensagem }}</p>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button matButton type="button" (click)="dialogRef.close(false)">Cancelar</button>
      <button
        matButton="filled"
        type="button"
        [class.acao-destrutiva]="dados.destrutivo"
        (click)="dialogRef.close(true)"
      >
        {{ dados.textoConfirmar ?? 'Confirmar' }}
      </button>
    </mat-dialog-actions>
  `,
  styles: `
    .acao-destrutiva {
      --mat-button-filled-container-color: var(--mat-sys-error);
      --mat-button-filled-label-text-color: var(--mat-sys-on-error);
    }
  `,
})
export class ConfirmacaoDialog {
  /** Referência ao diálogo aberto, usada para devolver a decisão do usuário. */
  protected readonly dialogRef = inject<MatDialogRef<ConfirmacaoDialog, boolean>>(MatDialogRef);

  /** Conteúdo a exibir. */
  protected readonly dados = inject<DadosConfirmacao>(MAT_DIALOG_DATA);
}
