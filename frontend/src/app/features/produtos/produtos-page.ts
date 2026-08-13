import { DecimalPipe } from '@angular/common';
import {
  AfterViewInit,
  Component,
  ElementRef,
  inject,
  OnDestroy,
  OnInit,
  signal,
  viewChild,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import {
  BehaviorSubject,
  catchError,
  combineLatest,
  debounceTime,
  distinctUntilChanged,
  of,
  startWith,
  Subject,
  Subscription,
  switchMap,
  tap,
} from 'rxjs';
import { ProdutosApi } from '../../core/api/produtos-api';
import { ErroApi, Pagina } from '../../core/models/comum';
import { Produto } from '../../core/models/produto';
import { NotificacaoService } from '../../core/services/notificacao';
import { ConfirmacaoDialog } from '../../shared/confirmacao-dialog';
import { EstadoLista } from '../../shared/estado-lista';
import { ProdutoFormDialog } from './produto-form-dialog';

/**
 * Tela de cadastro de produtos.
 *
 * Ciclos de vida usados aqui:
 * - `ngOnInit` monta o fluxo reativo de busca + paginação e faz a primeira carga;
 * - `ngAfterViewInit` põe o foco no campo de busca, que só existe depois da view pronta;
 * - `ngOnDestroy` cancela a assinatura, evitando vazamento ao sair da tela.
 */
@Component({
  selector: 'app-produtos-page',
  imports: [
    MatCardModule,
    MatTableModule,
    MatPaginatorModule,
    MatFormFieldModule,
    MatInputModule,
    MatButtonModule,
    MatIconModule,
    MatTooltipModule,
    MatDialogModule,
    DecimalPipe,
    EstadoLista,
  ],
  templateUrl: './produtos-page.html',
  styleUrl: './produtos-page.scss',
})
export class ProdutosPage implements OnInit, AfterViewInit, OnDestroy {
  private readonly api = inject(ProdutosApi);
  private readonly dialog = inject(MatDialog);
  private readonly notificacao = inject(NotificacaoService);

  private readonly campoBusca = viewChild<ElementRef<HTMLInputElement>>('campoBusca');

  /** Texto de busca digitado pelo usuário. */
  private readonly busca$ = new BehaviorSubject<string>('');

  /** Página e tamanho de página atuais. */
  private readonly paginacao$ = new BehaviorSubject<{ pagina: number; tamanho: number }>({
    pagina: 1,
    tamanho: 10,
  });

  /** Dispara uma recarga sem alterar filtro nem paginação. */
  private readonly recarregar$ = new Subject<void>();

  private assinatura?: Subscription;

  /** Colunas exibidas na tabela. */
  protected readonly colunas = ['codigo', 'descricao', 'saldo', 'acoes'];

  /** Produtos da página atual. */
  protected readonly produtos = signal<Produto[]>([]);

  /** Total de produtos que atendem ao filtro. */
  protected readonly total = signal(0);

  /** Página atual (base 0, como o paginator do Material espera). */
  protected readonly indicePagina = signal(0);

  /** Tamanho de página atual. */
  protected readonly tamanhoPagina = signal(10);

  /** Indica que a listagem está sendo carregada. */
  protected readonly carregando = signal(false);

  /** Erro da última tentativa de carregamento. */
  protected readonly erro = signal<ErroApi | null>(null);

  /** Indica que o filtro atual não retornou nenhum produto. */
  protected readonly vazio = signal(false);

  /** Texto de busca atualmente aplicado, usado nas mensagens de lista vazia. */
  protected readonly buscaAtual = signal('');

  /** @inheritdoc */
  ngOnInit(): void {
    this.assinatura = combineLatest([
      // Só o texto de busca é debounced: trocar de página deve responder na hora.
      this.busca$.pipe(debounceTime(300), distinctUntilChanged()),
      this.paginacao$,
      this.recarregar$.pipe(startWith(undefined)),
    ])
      .pipe(
        tap(([busca]) => {
          this.buscaAtual.set(busca);
          this.carregando.set(true);
          this.erro.set(null);
        }),
        // switchMap descarta a resposta de uma busca anterior que ainda estava a
        // caminho — sem isso, uma requisição lenta poderia sobrescrever a mais recente.
        switchMap(([busca, paginacao]) =>
          this.api.listar(busca, paginacao.pagina, paginacao.tamanho).pipe(
            catchError((falha: ErroApi) => {
              this.erro.set(falha);
              return of<Pagina<Produto>>({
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
        this.produtos.set(pagina.itens);
        this.total.set(pagina.total);
        this.vazio.set(pagina.itens.length === 0 && this.erro() === null);
      });
  }

  /** @inheritdoc */
  ngAfterViewInit(): void {
    // A tela é operada majoritariamente pela busca; deixar o cursor pronto nela
    // economiza um clique a cada visita.
    this.campoBusca()?.nativeElement.focus();
  }

  /** @inheritdoc */
  ngOnDestroy(): void {
    this.assinatura?.unsubscribe();
    this.busca$.complete();
    this.paginacao$.complete();
    this.recarregar$.complete();
  }

  /** Aplica o texto digitado no campo de busca. */
  protected buscar(termo: string): void {
    // Toda nova busca volta para a primeira página; senão o usuário poderia
    // cair numa página que não existe mais no novo conjunto de resultados.
    this.indicePagina.set(0);
    this.paginacao$.next({ pagina: 1, tamanho: this.tamanhoPagina() });
    this.busca$.next(termo);
  }

  /** Reage à troca de página ou de tamanho de página. */
  protected aoPaginar(evento: PageEvent): void {
    this.indicePagina.set(evento.pageIndex);
    this.tamanhoPagina.set(evento.pageSize);
    this.paginacao$.next({ pagina: evento.pageIndex + 1, tamanho: evento.pageSize });
  }

  /** Recarrega a listagem mantendo filtro e página. */
  protected recarregar(): void {
    this.recarregar$.next();
  }

  /** Abre o formulário de cadastro de um novo produto. */
  protected novoProduto(): void {
    this.abrirFormulario(null);
  }

  /** Abre o formulário de edição de um produto existente. */
  protected editar(produto: Produto): void {
    this.abrirFormulario(produto);
  }

  /** Exclui um produto após confirmação do usuário. */
  protected excluir(produto: Produto): void {
    this.dialog
      .open(ConfirmacaoDialog, {
        data: {
          titulo: 'Excluir produto',
          mensagem: `O produto "${produto.descricao}" (${produto.codigo}) será removido do catálogo. Notas já impressas não são afetadas.`,
          textoConfirmar: 'Excluir',
          destrutivo: true,
        },
      })
      .afterClosed()
      .subscribe((confirmado) => {
        if (!confirmado) {
          return;
        }

        this.api.excluir(produto.id).subscribe({
          next: () => {
            this.notificacao.sucesso('Produto excluído.');
            this.recarregar();
          },
          error: (falha: ErroApi) => this.notificacao.erro(falha),
        });
      });
  }

  /** Abre o diálogo de formulário e recarrega a lista quando algo é gravado. */
  private abrirFormulario(produto: Produto | null): void {
    this.dialog
      .open(ProdutoFormDialog, { data: { produto }, autoFocus: false })
      .afterClosed()
      .subscribe((gravou) => {
        if (gravou) {
          this.recarregar();
        }
      });
  }
}
