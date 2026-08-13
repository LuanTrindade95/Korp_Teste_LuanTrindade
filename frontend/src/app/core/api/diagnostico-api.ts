import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of } from 'rxjs';
import { environment } from '../../../environments/environment';
import { FalhaSimulada, ModoFalha, StatusDependencias } from '../models/diagnostico';

/** Acesso aos endpoints de saúde e de simulação de falha dos dois microsserviços. */
@Injectable({ providedIn: 'root' })
export class DiagnosticoApi {
  private readonly http = inject(HttpClient);

  /**
   * Verifica se o serviço de Estoque responde.
   * Nunca falha: "não respondeu" já é a informação que interessa.
   */
  saudeEstoque(): Observable<boolean> {
    return this.http.get(`${environment.estoqueApiUrl}/health`).pipe(
      map(() => true),
      catchError(() => of(false)),
    );
  }

  /** Verifica se o serviço de Faturamento responde. Nunca falha. */
  saudeFaturamento(): Observable<boolean> {
    return this.http.get(`${environment.faturamentoApiUrl}/health`).pipe(
      map(() => true),
      catchError(() => of(false)),
    );
  }

  /** Consulta como o Faturamento enxerga a sua dependência no Estoque. */
  dependencias(): Observable<StatusDependencias | null> {
    return this.http
      .get<StatusDependencias>(`${environment.faturamentoApiUrl}/api/diagnostico/dependencias`)
      .pipe(catchError(() => of(null)));
  }

  /** Consulta o estado atual da simulação de falha do Estoque. */
  obterFalhaSimulada(): Observable<FalhaSimulada> {
    return this.http.get<FalhaSimulada>(
      `${environment.estoqueApiUrl}/api/diagnostico/falha-simulada`,
    );
  }

  /**
   * Liga ou desliga a simulação de falha do Estoque.
   * @param habilitado Novo estado da simulação.
   * @param modo Modo de falha aplicado quando habilitada.
   */
  configurarFalhaSimulada(habilitado: boolean, modo: ModoFalha): Observable<FalhaSimulada> {
    return this.http.post<FalhaSimulada>(
      `${environment.estoqueApiUrl}/api/diagnostico/falha-simulada`,
      { habilitado, modo },
    );
  }
}
