import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatCardModule } from '@angular/material/card';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { Router, RouterLink } from '@angular/router';
import {
  BehaviorSubject,
  catchError,
  combineLatest,
  debounceTime,
  distinctUntilChanged,
  finalize,
  of,
  startWith,
  Subject,
  Subscription,
  switchMap,
  tap,
} from 'rxjs';
import { NotasApi } from '../../core/api/notas-api';
import { ErroApi, Pagina } from '../../core/models/comum';
import { NotaFiscal, StatusNotaFiscal } from '../../core/models/nota-fiscal';
import { NotificacaoService } from '../../core/services/notificacao';
import { MonitorSaudeService } from '../../core/services/monitor-saude';
import { ConfirmacaoDialog } from '../../shared/confirmacao-dialog';
import { EstadoLista } from '../../shared/estado-lista';
import { StatusNotaChip } from '../../shared/status-nota-chip';

/**
 * Listagem de notas fiscais, com filtro por status e a ação de impressão.
 *
 * Ciclos de vida usados aqui:
 * - `ngOnInit` monta o fluxo reativo de filtro + paginação;
 * - `ngOnDestroy` encerra a assinatura e os subjects.
 */
@Component({
  selector: 'app-notas-page',
  imports: [
    RouterLink,
    MatCardModule,
    MatTableModule,
    MatPaginatorModule,
    MatFormFieldModule,
    MatInputModule,
    MatButtonModule,
    MatButtonToggleModule,
    MatIconModule,
    MatTooltipModule,
    MatDialogModule,
    MatProgressSpinnerModule,
    DatePipe,
    DecimalPipe,
    EstadoLista,
    StatusNotaChip,
  ],
  templateUrl: './notas-page.html',
  styleUrl: './notas-page.scss',
})
export class NotasPage implements OnInit, OnDestroy {
  private readonly api = inject(NotasApi);
  private readonly dialog = inject(MatDialog);
  private readonly router = inject(Router);
  private readonly notificacao = inject(NotificacaoService);
  private readonly monitor = inject(MonitorSaudeService);

  private readonly busca$ = new BehaviorSubject<string>('');
  private readonly status$ = new BehaviorSubject<StatusNotaFiscal | null>(null);
  private readonly paginacao$ = new BehaviorSubject<{ pagina: number; tamanho: number }>({
    pagina: 1,
    tamanho: 10,
  });
  private readonly recarregar$ = new Subject<void>();

  private assinatura?: Subscription;

  /** Colunas exibidas na tabela. */
  protected readonly colunas = ['numero', 'status', 'cliente', 'itens', 'criadaEm', 'acoes'];

  /** Notas da página atual. */
  protected readonly notas = signal<NotaFiscal[]>([]);

  /** Total de notas que atendem ao filtro. */
  protected readonly total = signal(0);

  /** Página atual (base 0). */
  protected readonly indicePagina = signal(0);

  /** Tamanho de página atual. */
  protected readonly tamanhoPagina = signal(10);

  /** Status selecionado no filtro. */
  protected readonly statusSelecionado = signal<StatusNotaFiscal | null>(null);

  /** Indica que a listagem está sendo carregada. */
  protected readonly carregando = signal(false);

  /** Erro da última tentativa de carregamento. */
  protected readonly erro = signal<ErroApi | null>(null);

  /** Indica que o filtro atual não retornou nenhuma nota. */
  protected readonly vazio = signal(false);

  /** Indica se algum filtro está aplicado (muda a mensagem de lista vazia). */
  protected readonly filtroAplicado = signal(false);

  /** Identificador da nota que está sendo impressa no momento, se houver. */
  protected readonly imprimindoId = signal<string | null>(null);

  /** Estado de saúde dos serviços — a impressão depende do Estoque estar no ar. */
  protected readonly saude = this.monitor.estado;

  /** @inheritdoc */
  ngOnInit(): void {
    this.assinatura = combineLatest([
      this.busca$.pipe(debounceTime(300), distinctUntilChanged()),
      this.status$.pipe(distinctUntilChanged()),
      this.paginacao$,
      this.recarregar$.pipe(startWith(undefined)),
    ])
      .pipe(
        tap(([busca, status]) => {
          this.filtroAplicado.set(Boolean(busca.trim()) || status !== null);
          this.carregando.set(true);
          this.erro.set(null);
        }),
        switchMap(([busca, status, paginacao]) =>
          this.api.listar(status, busca, paginacao.pagina, paginacao.tamanho).pipe(
            catchError((falha: ErroApi) => {
              this.erro.set(falha);
              return of<Pagina<NotaFiscal>>({
                itens: [],
                total: 0,
                pagina: paginacao.pagina,
                tamanhoPagina: paginacao.tamanho,
                totalPaginas: 0,
              });
            }),
          ),
        ),
        tap(() => this.carregando.set(false)),
      )
      .subscribe((pagina) => {
        this.notas.set(pagina.itens);
        this.total.set(pagina.total);
        this.vazio.set(pagina.itens.length === 0 && this.erro() === null);
      });
  }

  /** @inheritdoc */
  ngOnDestroy(): void {
    this.assinatura?.unsubscribe();
    this.busca$.complete();
    this.status$.complete();
    this.paginacao$.complete();
    this.recarregar$.complete();
  }

  /** Aplica o texto digitado no campo de busca. */
  protected buscar(termo: string): void {
    this.voltarPrimeiraPagina();
    this.busca$.next(termo);
  }

  /** Aplica o filtro de status. */
  protected filtrarPorStatus(status: StatusNotaFiscal | null): void {
    this.statusSelecionado.set(status);
    this.voltarPrimeiraPagina();
    this.status$.next(status);
  }

  /** Reage à troca de página ou de tamanho de página. */
  protected aoPaginar(evento: PageEvent): void {
    this.indicePagina.set(evento.pageIndex);
    this.tamanhoPagina.set(evento.pageSize);
    this.paginacao$.next({ pagina: evento.pageIndex + 1, tamanho: evento.pageSize });
  }

  /** Recarrega a listagem mantendo filtros e página. */
  protected recarregar(): void {
    this.recarregar$.next();
  }

  /** Abre o detalhe de uma nota. */
  protected abrir(nota: NotaFiscal): void {
    this.router.navigate(['/notas', nota.id]);
  }

  /**
   * Imprime a nota: baixa o estoque e fecha o documento.
   * O botão da linha exibe um indicador enquanto a operação está em andamento.
   */
  protected imprimir(nota: NotaFiscal, evento: Event): void {
    evento.stopPropagation();

    if (this.imprimindoId()) {
      return;
    }

    this.imprimindoId.set(nota.id);

    this.api
      .imprimir(nota.id)
      .pipe(finalize(() => this.imprimindoId.set(null)))
      .subscribe({
        next: (resultado) => {
          const baixas = resultado.movimento.itens
            .map((item) => `${item.codigo}: ${item.saldoAnterior} → ${item.saldoAtual}`)
            .join(' · ');

          this.notificacao.sucesso(
            `Nota ${resultado.nota.numero} impressa e fechada. Saldos atualizados — ${baixas}`,
          );
          this.recarregar();
        },
        error: (falha: ErroApi) => {
          this.notificacao.erro(falha);
          // O Estoque pode ter caído no meio do caminho: revalida o indicador do topo.
          this.monitor.verificarAgora();
          this.recarregar();
        },
      });
  }

  /** Exclui uma nota aberta após confirmação. */
  protected excluir(nota: NotaFiscal, evento: Event): void {
    evento.stopPropagation();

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
            this.recarregar();
          },
          error: (falha: ErroApi) => this.notificacao.erro(falha),
        });
      });
  }

  /** Volta para a primeira página ao trocar qualquer filtro. */
  private voltarPrimeiraPagina(): void {
    this.indicePagina.set(0);
    this.paginacao$.next({ pagina: 1, tamanho: this.tamanhoPagina() });
  }
}
