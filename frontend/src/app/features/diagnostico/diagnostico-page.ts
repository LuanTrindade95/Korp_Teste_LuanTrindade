import { DatePipe } from '@angular/common';
import { Component, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatTooltipModule } from '@angular/material/tooltip';
import { catchError, finalize, forkJoin, map, of, Subscription, switchMap, tap } from 'rxjs';
import { DiagnosticoApi } from '../../core/api/diagnostico-api';
import { NotasApi } from '../../core/api/notas-api';
import { ProdutosApi } from '../../core/api/produtos-api';
import { ErroApi } from '../../core/models/comum';
import { ModoFalha } from '../../core/models/diagnostico';
import { Produto } from '../../core/models/produto';
import { MonitorSaudeService } from '../../core/services/monitor-saude';
import { NotificacaoService } from '../../core/services/notificacao';

/** Uma linha do relato do teste de concorrência. */
interface PassoTeste {
  texto: string;
  tipo: 'info' | 'sucesso' | 'erro';
}

/**
 * Tela de diagnóstico: saúde dos microsserviços, simulação de falha do Estoque e
 * teste de concorrência.
 *
 * Ciclos de vida usados aqui:
 * - `ngOnInit` carrega o estado da falha simulada e a lista de produtos do teste;
 * - `ngOnDestroy` cancela a assinatura em andamento.
 */
@Component({
  selector: 'app-diagnostico-page',
  imports: [
    FormsModule,
    MatCardModule,
    MatButtonModule,
    MatIconModule,
    MatSlideToggleModule,
    MatSelectModule,
    MatFormFieldModule,
    MatTooltipModule,
    MatProgressSpinnerModule,
    DatePipe,
  ],
  templateUrl: './diagnostico-page.html',
  styleUrl: './diagnostico-page.scss',
})
export class DiagnosticoPage implements OnInit, OnDestroy {
  private readonly diagnosticoApi = inject(DiagnosticoApi);
  private readonly produtosApi = inject(ProdutosApi);
  private readonly notasApi = inject(NotasApi);
  private readonly monitor = inject(MonitorSaudeService);
  private readonly notificacao = inject(NotificacaoService);

  private assinaturaTeste?: Subscription;

  /** Estado de saúde dos dois microsserviços. */
  protected readonly saude = this.monitor.estado;

  /** Indica se a simulação de falha do Estoque está ativa. */
  protected readonly falhaHabilitada = signal(false);

  /** Modo de falha selecionado. */
  protected readonly modoFalha = signal<ModoFalha>('Erro');

  /** Indica que a configuração da falha simulada está sendo alterada. */
  protected readonly alterandoFalha = signal(false);

  /** Produtos disponíveis para o teste de concorrência. */
  protected readonly produtos = signal<Produto[]>([]);

  /** Produto selecionado para o teste. */
  protected readonly produtoTeste = signal<string>('');

  /** Indica que o teste de concorrência está em execução. */
  protected readonly testeRodando = signal(false);

  /** Relato passo a passo do teste. */
  protected readonly passos = signal<PassoTeste[]>([]);

  /** @inheritdoc */
  ngOnInit(): void {
    this.carregarEstadoFalha();
    this.carregarProdutos();
  }

  /** @inheritdoc */
  ngOnDestroy(): void {
    this.assinaturaTeste?.unsubscribe();
  }

  /** Força uma verificação imediata de saúde dos dois serviços. */
  protected verificarAgora(): void {
    this.monitor.verificarAgora();
  }

  /** Liga ou desliga a simulação de falha do serviço de Estoque. */
  protected alternarFalha(habilitado: boolean): void {
    this.alterandoFalha.set(true);

    this.diagnosticoApi
      .configurarFalhaSimulada(habilitado, this.modoFalha())
      .pipe(finalize(() => this.alterandoFalha.set(false)))
      .subscribe({
        next: (estado) => {
          this.falhaHabilitada.set(estado.habilitado);
          this.modoFalha.set(estado.modo);
          this.notificacao.informacao(
            estado.habilitado
              ? 'Falha simulada LIGADA: o serviço de Estoque passará a recusar as chamadas de negócio.'
              : 'Falha simulada DESLIGADA: o serviço de Estoque voltou ao normal.',
          );
          this.monitor.verificarAgora();
        },
        error: (falha: ErroApi) => {
          this.falhaHabilitada.set(!habilitado);
          this.notificacao.erro(falha);
        },
      });
  }

  /** Aplica a troca de modo mantendo o estado atual da simulação. */
  protected trocarModo(modo: ModoFalha): void {
    this.modoFalha.set(modo);

    if (this.falhaHabilitada()) {
      this.alternarFalha(true);
    }
  }

  /**
   * Executa o cenário de concorrência descrito no enunciado: um produto com saldo 1
   * disputado por duas notas impressas ao mesmo tempo.
   *
   * O teste ajusta o saldo para 1 antes de começar, para o resultado ser sempre o
   * mesmo, e dispara as duas impressões em paralelo com `forkJoin`. O `catchError`
   * fica dentro de cada chamada: assim a falha esperada de uma delas não cancela a
   * outra, e as duas respostas chegam para comparação.
   */
  protected executarTesteConcorrencia(): void {
    const produtoId = this.produtoTeste();
    if (!produtoId || this.testeRodando()) {
      return;
    }

    this.testeRodando.set(true);
    this.passos.set([]);
    this.registrar('Preparando o cenário: ajustando o saldo do produto para 1 unidade.', 'info');

    let resultados: PassoTeste[] = [];

    this.assinaturaTeste = this.produtosApi
      .obter(produtoId)
      .pipe(
        switchMap((produto) =>
          this.produtosApi.atualizar(produto.id, {
            codigo: produto.codigo,
            descricao: produto.descricao,
            saldo: 1,
          }),
        ),
        tap((produto) =>
          this.registrar(`Saldo de ${produto.codigo} ajustado para 1 unidade.`, 'info'),
        ),
        switchMap((produto) =>
          forkJoin([
            this.notasApi.criar({
              cliente: 'Teste de concorrência A',
              itens: [{ produtoId: produto.id, quantidade: 1 }],
            }),
            this.notasApi.criar({
              cliente: 'Teste de concorrência B',
              itens: [{ produtoId: produto.id, quantidade: 1 }],
            }),
          ]),
        ),
        tap((notas) =>
          this.registrar(
            `Notas ${notas[0].numero} e ${notas[1].numero} criadas, cada uma pedindo 1 unidade.`,
            'info',
          ),
        ),
        tap(() => this.registrar('Disparando as duas impressões simultaneamente...', 'info')),
        switchMap((notas) =>
          forkJoin(
            notas.map((nota) =>
              this.notasApi.imprimir(nota.id).pipe(
                map(
                  (resultado): PassoTeste => ({
                    tipo: 'sucesso',
                    texto: `Nota ${nota.numero}: impressa. Saldo ${resultado.movimento.itens[0].saldoAnterior} → ${resultado.movimento.itens[0].saldoAtual}.`,
                  }),
                ),
                catchError((falha: ErroApi) =>
                  of<PassoTeste>({
                    tipo: 'erro',
                    texto: `Nota ${nota.numero}: recusada. ${falha.mensagem}`,
                  }),
                ),
              ),
            ),
          ),
        ),
        tap((saida) => (resultados = saida)),
        switchMap(() => this.produtosApi.obter(produtoId)),
        finalize(() => this.testeRodando.set(false)),
      )
      .subscribe({
        next: (produto) => {
          resultados.forEach((resultado) => this.registrar(resultado.texto, resultado.tipo));

          const sucessos = resultados.filter((r) => r.tipo === 'sucesso').length;
          this.registrar(
            `Saldo final de ${produto.codigo}: ${produto.saldo}. ${sucessos} de 2 impressões concluídas — o saldo nunca ficou negativo.`,
            sucessos === 1 ? 'sucesso' : 'erro',
          );
        },
        error: (falha: ErroApi) => {
          this.registrar(`O teste não pôde ser concluído: ${falha.mensagem}`, 'erro');
          this.notificacao.erro(falha);
        },
      });
  }

  /** Carrega o estado atual da simulação de falha. */
  private carregarEstadoFalha(): void {
    this.diagnosticoApi.obterFalhaSimulada().subscribe({
      next: (estado) => {
        this.falhaHabilitada.set(estado.habilitado);
        this.modoFalha.set(estado.modo);
      },
      // Se nem o endpoint de diagnóstico responde, o serviço está realmente fora do ar
      // e o cartão de saúde já comunica isso — não há o que reportar aqui.
      error: () => this.falhaHabilitada.set(false),
    });
  }

  /** Carrega os produtos que podem ser usados no teste de concorrência. */
  private carregarProdutos(): void {
    this.produtosApi.listar('', 1, 100).subscribe({
      next: (pagina) => {
        this.produtos.set(pagina.itens);
        if (pagina.itens.length > 0) {
          this.produtoTeste.set(pagina.itens[0].id);
        }
      },
      error: () => this.produtos.set([]),
    });
  }

  /** Acrescenta uma linha ao relato do teste. */
  private registrar(texto: string, tipo: PassoTeste['tipo']): void {
    this.passos.update((atual) => [...atual, { texto, tipo }]);
  }
}
