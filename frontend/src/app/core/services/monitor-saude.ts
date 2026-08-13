import { inject, Injectable, signal } from '@angular/core';
import { forkJoin, map, Observable, Subscription, switchMap, timer } from 'rxjs';
import { DiagnosticoApi } from '../api/diagnostico-api';

/** Resultado de uma verificação dos dois serviços. */
export interface EstadoServicos {
  estoqueOnline: boolean;
  faturamentoOnline: boolean;
  verificadoEm: Date;
}

/**
 * Monitora a saúde dos dois microsserviços em segundo plano.
 *
 * Usa `timer` + `switchMap` em vez de `setInterval`: se uma verificação demorar mais
 * que o intervalo, a anterior é cancelada e não se acumulam requisições pendentes.
 * A assinatura é única e compartilhada por toda a aplicação — quem quiser o estado
 * lê o signal, sem abrir uma nova rodada de polling.
 */
@Injectable({ providedIn: 'root' })
export class MonitorSaudeService {
  private static readonly IntervaloMs = 15000;

  private readonly api = inject(DiagnosticoApi);
  private assinatura?: Subscription;

  /** Estado mais recente conhecido dos dois serviços. */
  readonly estado = signal<EstadoServicos>({
    estoqueOnline: true,
    faturamentoOnline: true,
    verificadoEm: new Date(),
  });

  /** Inicia o monitoramento periódico. Chamar mais de uma vez não duplica o polling. */
  iniciar(): void {
    if (this.assinatura) {
      return;
    }

    this.assinatura = timer(0, MonitorSaudeService.IntervaloMs)
      .pipe(switchMap(() => this.verificar()))
      .subscribe((estado) => this.estado.set(estado));
  }

  /** Interrompe o monitoramento e libera a assinatura. */
  parar(): void {
    this.assinatura?.unsubscribe();
    this.assinatura = undefined;
  }

  /** Executa uma verificação imediata, fora do ciclo periódico. */
  verificarAgora(): void {
    this.verificar().subscribe((estado) => this.estado.set(estado));
  }

  /** Consulta os dois serviços em paralelo. */
  private verificar(): Observable<EstadoServicos> {
    return forkJoin({
      estoqueOnline: this.api.saudeEstoque(),
      faturamentoOnline: this.api.saudeFaturamento(),
    }).pipe(map((resultado) => ({ ...resultado, verificadoEm: new Date() })));
  }
}
