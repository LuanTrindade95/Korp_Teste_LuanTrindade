import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatDividerModule } from '@angular/material/divider';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { finalize, switchMap } from 'rxjs';
import { NotasApi } from '../../core/api/notas-api';
import { ErroApi } from '../../core/models/comum';
import { MovimentoEstoque, NotaFiscal } from '../../core/models/nota-fiscal';
import { MonitorSaudeService } from '../../core/services/monitor-saude';
import { NotificacaoService } from '../../core/services/notificacao';
import { ConfirmacaoDialog } from '../../shared/confirmacao-dialog';
import { StatusNotaChip } from '../../shared/status-nota-chip';

/**
 * Detalhe da nota fiscal e ponto onde a impressão acontece.
 *
 * A impressão é a operação que atravessa os dois microsserviços, então esta tela
 * mostra explicitamente o que aconteceu: indicador enquanto processa, saldos antes
 * e depois em caso de sucesso, e o motivo exato em caso de falha.
 *
 * Ciclo de vida usado aqui: `ngOnInit` carrega a nota a partir do id da rota.
 */
@Component({
  selector: 'app-nota-detalhe-page',
  imports: [
    RouterLink,
    MatCardModule,
    MatTableModule,
    MatButtonModule,
    MatIconModule,
    MatDividerModule,
    MatTooltipModule,
    MatDialogModule,
    MatProgressSpinnerModule,
    DatePipe,
    DecimalPipe,
    StatusNotaChip,
  ],
  templateUrl: './nota-detalhe-page.html',
  styleUrl: './nota-detalhe-page.scss',
})
export class NotaDetalhePage implements OnInit {
  private readonly api = inject(NotasApi);
  private readonly rota = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly dialog = inject(MatDialog);
  private readonly notificacao = inject(NotificacaoService);
  private readonly monitor = inject(MonitorSaudeService);
  private readonly destroyRef = inject(DestroyRef);

  /** Colunas da tabela de itens. */
  protected readonly colunas = ['codigo', 'descricao', 'quantidade'];

  /** Colunas da tabela de saldos movimentados. */
  protected readonly colunasMovimento = ['codigo', 'quantidade', 'saldoAnterior', 'saldoAtual'];

  /** Nota carregada. */
  protected readonly nota = signal<NotaFiscal | null>(null);

  /** Indica que a nota está sendo carregada. */
  protected readonly carregando = signal(true);

  /** Erro de carregamento da nota. */
  protected readonly erro = signal<ErroApi | null>(null);

  /** Indica que a impressão está em andamento. */
  protected readonly imprimindo = signal(false);

  /** Erro da última tentativa de impressão. */
  protected readonly erroImpressao = signal<ErroApi | null>(null);

  /** Movimento de estoque gerado pela impressão bem-sucedida. */
  protected readonly movimento = signal<MovimentoEstoque | null>(null);

  /** Estado de saúde dos serviços. */
  protected readonly saude = this.monitor.estado;

  /** Data/hora em que a página foi aberta, usada no rodapé do documento impresso. */
  protected readonly emitidoEm = new Date();

  /** @inheritdoc */
  ngOnInit(): void {
    this.rota.paramMap
      .pipe(
        switchMap((parametros) => {
          this.carregando.set(true);
          this.erro.set(null);
          return this.api.obter(parametros.get('id')!);
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (nota) => {
          this.nota.set(nota);
          this.carregando.set(false);
        },
        error: (falha: ErroApi) => {
          this.erro.set(falha);
          this.carregando.set(false);
        },
      });
  }

  /**
   * Executa a impressão da nota.
   *
   * Repetir a chamada é seguro: o Faturamento reenvia sempre a mesma chave de
   * idempotência, então o Estoque nunca baixa o saldo duas vezes pela mesma nota.
   */
  protected imprimir(): void {
    const nota = this.nota();
    if (!nota || this.imprimindo()) {
      return;
    }

    this.imprimindo.set(true);
    this.erroImpressao.set(null);

    this.api
      .imprimir(nota.id)
      .pipe(finalize(() => this.imprimindo.set(false)))
      .subscribe({
        next: (resultado) => {
          this.nota.set(resultado.nota);
          this.movimento.set(resultado.movimento);

          if (resultado.estoqueJaHaviaSidoBaixado) {
            this.notificacao.informacao(
              `Nota ${resultado.nota.numero} fechada. O estoque já havia sido baixado numa tentativa anterior e não foi debitado de novo.`,
            );
          } else {
            this.notificacao.sucesso(
              `Nota ${resultado.nota.numero} impressa. Saldo dos produtos atualizado no Estoque.`,
            );
          }
        },
        error: (falha: ErroApi) => {
          this.erroImpressao.set(falha);
          this.notificacao.erro(falha);
          this.monitor.verificarAgora();
        },
      });
  }

  /** Abre a caixa de impressão do navegador com o documento da nota. */
  protected imprimirDocumento(): void {
    window.print();
  }

  /** Exclui a nota (apenas quando ainda aberta). */
  protected excluir(): void {
    const nota = this.nota();
    if (!nota) {
      return;
    }

    this.dialog
      .open(ConfirmacaoDialog, {
        data: {
          titulo: 'Excluir nota fiscal',
          mensagem: `A nota ${nota.numero} será excluída. Como ela ainda não foi impressa, nenhum saldo de estoque é afetado.`,
          textoConfirmar: 'Excluir',
          destrutivo: true,
        },
      })
      .afterClosed()
      .subscribe((confirmado) => {
        if (!confirmado) {
          return;
        }

        this.api.excluir(nota.id).subscribe({
          next: () => {
            this.notificacao.sucesso(`Nota ${nota.numero} excluída.`);
            this.router.navigate(['/notas']);
          },
          error: (falha: ErroApi) => this.notificacao.erro(falha),
        });
      });
  }
}
