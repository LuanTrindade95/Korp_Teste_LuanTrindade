import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Pagina } from '../models/comum';
import {
  NotaFiscal,
  ResultadoImpressao,
  SalvarNotaFiscal,
  StatusNotaFiscal,
} from '../models/nota-fiscal';

/** Acesso ao microsserviço de Faturamento. */
@Injectable({ providedIn: 'root' })
export class NotasApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.faturamentoApiUrl}/api/notas`;

  /**
   * Lista notas fiscais com filtro e paginação.
   * @param status Status desejado, ou `null` para todos.
   * @param busca Texto aplicado ao número e ao cliente.
   * @param pagina Página desejada (base 1).
   * @param tamanhoPagina Itens por página.
   */
  listar(
    status: StatusNotaFiscal | null,
    busca: string,
    pagina: number,
    tamanhoPagina: number,
  ): Observable<Pagina<NotaFiscal>> {
    let parametros = new HttpParams()
      .set('pagina', pagina)
      .set('tamanhoPagina', tamanhoPagina);

    if (status) {
      parametros = parametros.set('status', status);
    }

    if (busca.trim()) {
      parametros = parametros.set('busca', busca.trim());
    }

    return this.http.get<Pagina<NotaFiscal>>(this.url, { params: parametros });
  }

  /** Obtém uma nota fiscal pelo identificador. */
  obter(id: string): Observable<NotaFiscal> {
    return this.http.get<NotaFiscal>(`${this.url}/${id}`);
  }

  /** Cria uma nota fiscal com status Aberta e numeração sequencial. */
  criar(nota: SalvarNotaFiscal): Observable<NotaFiscal> {
    return this.http.post<NotaFiscal>(this.url, nota);
  }

  /** Atualiza uma nota fiscal que ainda está aberta. */
  atualizar(id: string, nota: SalvarNotaFiscal): Observable<NotaFiscal> {
    return this.http.put<NotaFiscal>(`${this.url}/${id}`, nota);
  }

  /** Exclui uma nota fiscal que ainda está aberta. */
  excluir(id: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/${id}`);
  }

  /**
   * Imprime a nota: o Faturamento baixa o saldo no Estoque e fecha o documento.
   * É a única operação da aplicação que envolve os dois microsserviços.
   */
  imprimir(id: string): Observable<ResultadoImpressao> {
    return this.http.post<ResultadoImpressao>(`${this.url}/${id}/imprimir`, {});
  }
}
