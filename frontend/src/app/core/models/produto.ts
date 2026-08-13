/** Produto do catálogo do serviço de Estoque. */
export interface Produto {
  id: string;
  codigo: string;
  descricao: string;
  saldo: number;
  versao: number;
  criadoEm: string;
  atualizadoEm: string;
}

/** Dados enviados ao criar ou editar um produto. */
export interface SalvarProduto {
  codigo: string;
  descricao: string;
  saldo: number;
}
