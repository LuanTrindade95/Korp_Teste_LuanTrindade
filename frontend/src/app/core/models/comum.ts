/** Página de resultados devolvida pelas listagens das duas APIs. */
export interface Pagina<T> {
  itens: T[];
  total: number;
  pagina: number;
  tamanhoPagina: number;
  totalPaginas: number;
}

/** Item sem saldo suficiente, devolvido pelo Estoque junto ao erro de baixa. */
export interface ItemSemSaldo {
  produtoId: string;
  codigo: string;
  descricao: string;
  saldoDisponivel: number;
  quantidadeSolicitada: number;
}

/**
 * Erro normalizado pelo interceptor a partir do ProblemDetails das APIs.
 * Toda a aplicação trabalha com este formato — nenhuma tela precisa saber
 * como o back-end estrutura os erros.
 */
export interface ErroApi {
  /** Código estável do erro (ex.: `SALDO_INSUFICIENTE`). */
  codigo: string;
  /** Mensagem pronta para exibição ao usuário. */
  mensagem: string;
  /** Status HTTP; 0 quando o servidor não pôde ser alcançado. */
  status: number;
  /** Erros de validação por campo, quando houver. */
  camposInvalidos?: Record<string, string[]>;
  /** Itens sem saldo, quando o erro for `SALDO_INSUFICIENTE`. */
  itensSemSaldo?: ItemSemSaldo[];
  /** Indica se faz sentido oferecer "tentar novamente" ao usuário. */
  recuperavel: boolean;
}
