import { Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { finalize, forkJoin, of, switchMap } from 'rxjs';
import { NotasApi } from '../../core/api/notas-api';
import { ProdutosApi } from '../../core/api/produtos-api';
import { ErroApi } from '../../core/models/comum';
import { NotaFiscal } from '../../core/models/nota-fiscal';
import { Produto } from '../../core/models/produto';
import { NotificacaoService } from '../../core/services/notificacao';

/** Tipagem do grupo de formulário de um item da nota. */
type GrupoItem = FormGroup<{
  produtoId: FormControl<string>;
  quantidade: FormControl<number>;
}>;

/**
 * Formulário de criação e edição de nota fiscal.
 *
 * Ciclo de vida usado aqui: `ngOnInit` carrega, em paralelo, o catálogo de produtos
 * (serviço de Estoque) e — quando é edição — a própria nota (serviço de Faturamento).
 */
@Component({
  selector: 'app-nota-form-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatButtonModule,
    MatIconModule,
    MatTooltipModule,
    MatProgressSpinnerModule,
  ],
  templateUrl: './nota-form-page.html',
  styleUrl: './nota-form-page.scss',
})
export class NotaFormPage implements OnInit {
  private readonly notasApi = inject(NotasApi);
  private readonly produtosApi = inject(ProdutosApi);
  private readonly notificacao = inject(NotificacaoService);
  private readonly router = inject(Router);
  private readonly rota = inject(ActivatedRoute);
  private readonly fb = inject(FormBuilder);
  private readonly destroyRef = inject(DestroyRef);

  /** Identificador da nota em edição, ou `null` quando é uma nota nova. */
  protected readonly notaId = signal<string | null>(null);

  /** Nota carregada, quando em modo de edição. */
  protected readonly nota = signal<NotaFiscal | null>(null);

  /** Catálogo de produtos disponíveis para inclusão. */
  protected readonly produtos = signal<Produto[]>([]);

  /** Indica que a tela ainda está carregando os dados iniciais. */
  protected readonly carregando = signal(true);

  /** Indica que a gravação está em andamento. */
  protected readonly salvando = signal(false);

  /** Erro impeditivo (carregamento inicial ou gravação). */
  protected readonly erro = signal<ErroApi | null>(null);

  /** Formulário reativo da nota. */
  protected readonly formulario = this.fb.nonNullable.group({
    cliente: ['', [Validators.maxLength(160)]],
    itens: this.fb.array<GrupoItem>([]),
  });

  /** Soma das quantidades informadas, exibida no resumo. */
  protected readonly quantidadeTotal = signal(0);

  /** Indica se a tela está em modo de edição. */
  protected readonly edicao = computed(() => this.notaId() !== null);

  /** @inheritdoc */
  ngOnInit(): void {
    // takeUntilDestroyed encerra as assinaturas junto com o componente — dispensa
    // guardar Subscription e implementar OnDestroy só para isso.
    this.formulario.controls.itens.valueChanges
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.recalcularTotal());

    this.rota.paramMap
      .pipe(
        switchMap((parametros) => {
          const id = parametros.get('id');
          this.notaId.set(id);
          this.carregando.set(true);
          this.erro.set(null);

          // Uma única espera para as duas chamadas: a tela só aparece completa.
          return forkJoin({
            produtos: this.produtosApi.listar('', 1, 100),
            nota: id ? this.notasApi.obter(id) : of(null),
          });
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: ({ produtos, nota }) => {
          this.produtos.set(produtos.itens);
          this.carregando.set(false);

          if (nota) {
            this.nota.set(nota);

            if (nota.status !== 'Aberta') {
              this.notificacao.informacao(
                `A nota ${nota.numero} já foi impressa e não pode mais ser alterada.`,
              );
              this.router.navigate(['/notas', nota.id]);
              return;
            }

            this.formulario.controls.cliente.setValue(nota.cliente ?? '');
            nota.itens.forEach((item) => this.adicionarItem(item.produtoId, item.quantidade));
          } else {
            this.adicionarItem();
          }

          this.recalcularTotal();
        },
        error: (falha: ErroApi) => {
          this.carregando.set(false);
          this.erro.set(falha);
        },
      });
  }

  /** Itens do formulário. */
  protected get itens() {
    return this.formulario.controls.itens;
  }

  /** Acrescenta uma linha de item ao formulário. */
  protected adicionarItem(produtoId = '', quantidade = 1): void {
    this.itens.push(
      this.fb.nonNullable.group({
        produtoId: [produtoId, [Validators.required]],
        quantidade: [quantidade, [Validators.required, Validators.min(1)]],
      }) as GrupoItem,
    );
  }

  /** Remove uma linha de item do formulário. */
  protected removerItem(indice: number): void {
    this.itens.removeAt(indice);
    this.recalcularTotal();
  }

  /** Saldo atual do produto selecionado em uma linha, ou `null` se nada foi escolhido. */
  protected saldoDoItem(indice: number): number | null {
    const produtoId = this.itens.at(indice).controls.produtoId.value;
    return this.produtos().find((produto) => produto.id === produtoId)?.saldo ?? null;
  }

  /**
   * Indica que a quantidade pedida é maior que o saldo atual do produto.
   * É apenas um aviso: quem decide é o Estoque, no momento da impressão — entre
   * o cadastro e a impressão o saldo pode mudar.
   */
  protected excedeSaldo(indice: number): boolean {
    const saldo = this.saldoDoItem(indice);
    const quantidade = this.itens.at(indice).controls.quantidade.value;
    return saldo !== null && quantidade > saldo;
  }

  /** Grava a nota e navega para o detalhe. */
  protected salvar(): void {
    if (this.formulario.invalid || this.salvando()) {
      this.formulario.markAllAsTouched();
      return;
    }

    if (this.itens.length === 0) {
      this.notificacao.informacao('Inclua ao menos um produto na nota.');
      return;
    }

    this.salvando.set(true);
    this.erro.set(null);

    const valor = this.formulario.getRawValue();
    const requisicao = {
      cliente: valor.cliente.trim() || null,
      itens: valor.itens.map((item) => ({
        produtoId: item.produtoId!,
        quantidade: Number(item.quantidade),
      })),
    };

    const id = this.notaId();
    const operacao = id
      ? this.notasApi.atualizar(id, requisicao)
      : this.notasApi.criar(requisicao);

    operacao.pipe(finalize(() => this.salvando.set(false))).subscribe({
      next: (nota) => {
        this.notificacao.sucesso(
          id ? `Nota ${nota.numero} atualizada.` : `Nota ${nota.numero} criada com status Aberta.`,
        );
        this.router.navigate(['/notas', nota.id]);
      },
      error: (falha: ErroApi) => {
        this.erro.set(falha);
        this.notificacao.erro(falha);
      },
    });
  }

  /** Recalcula a soma das quantidades exibida no rodapé. */
  private recalcularTotal(): void {
    const total = this.itens.controls.reduce(
      (soma, grupo) => soma + (Number(grupo.controls.quantidade.value) || 0),
      0,
    );
    this.quantidadeTotal.set(total);
  }
}
