import { inject, Injectable } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';
import { ErroApi } from '../models/comum';

/** Ponto único de exibição de mensagens ao usuário. */
@Injectable({ providedIn: 'root' })
export class NotificacaoService {
  private readonly snackBar = inject(MatSnackBar);

  /** Exibe uma mensagem de sucesso. */
  sucesso(mensagem: string): void {
    this.snackBar.open(mensagem, 'Fechar', {
      duration: 4000,
      panelClass: ['notificacao-sucesso'],
    });
  }

  /** Exibe uma mensagem informativa. */
  informacao(mensagem: string): void {
    this.snackBar.open(mensagem, 'Fechar', {
      duration: 5000,
      panelClass: ['notificacao-informacao'],
    });
  }

  /**
   * Exibe um erro. Erros recuperáveis (serviço fora do ar) ficam mais tempo em tela,
   * porque a ação esperada do usuário é tentar de novo.
   */
  erro(erro: ErroApi): void {
    this.snackBar.open(erro.mensagem, 'Fechar', {
      duration: erro.recuperavel ? 9000 : 6000,
      panelClass: ['notificacao-erro'],
    });
  }
}
