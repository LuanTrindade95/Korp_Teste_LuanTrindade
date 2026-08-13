import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Pagina } from '../models/comum';
import { Produto, SalvarProduto } from '../models/produto';

/** Acesso ao microsserviço de Estoque para o cadastro de produtos. */
@Injectable({ providedIn: 'root' })
export class ProdutosApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.estoqueApiUrl}/api/produtos`;

  /**
   * Lista produtos com filtro e paginação.
   * @param busca Texto aplicado a código e descrição.
   * @param pagina Página desejada (base 1).
   * @param tamanhoPagina Itens por página.
   */
  listar(busca: string, pagina: number, tamanhoPagina: number): Observable<Pagina<Produto>> {
    let parametros = new HttpParams()
      .set('pagina', pagina)
      .set('tamanhoPagina', tamanhoPagina);

    if (busca.trim()) {
      parametros = parametros.set('busca', busca.trim());
    }

    return this.http.get<Pagina<Produto>>(this.url, { params: parametros });
  }

  /** Obtém um produto pelo identificador. */
  obter(id: string): Observable<Produto> {
    return this.http.get<Produto>(`${this.url}/${id}`);
  }

  /** Cadastra um novo produto. */
  criar(produto: SalvarProduto): Observable<Produto> {
    return this.http.post<Produto>(this.url, produto);
  }

  /** Atualiza um produto existente. */
  atualizar(id: string, produto: SalvarProduto): Observable<Produto> {
    return this.http.put<Produto>(`${this.url}/${id}`, produto);
  }

  /** Exclui um produto. */
  excluir(id: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/${id}`);
  }
}
