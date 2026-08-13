/** Situação de uma nota fiscal. */
export type StatusNotaFiscal = 'Aberta' | 'Fechada';

/** Item de uma nota fiscal. */
export interface ItemNotaFiscal {
  id: string;
  produtoId: string;
  produtoCodigo: string;
  produtoDescricao: string;
  quantidade: number;
}

/** Nota fiscal emitida pelo serviço de Faturamento. */
export interface NotaFiscal {
  id: string;
  numero: number;
  status: StatusNotaFiscal;
  cliente: string | null;
  criadaEm: string;
  impressaEm: string | null;
  quantidadeTotal: number;
  itens: ItemNotaFiscal[];
}

/** Item informado ao criar ou editar uma nota. */
export interface SalvarItemNota {
  produtoId: string;
  quantidade: number;
}

/** Dados enviados ao criar ou editar uma nota fiscal. */
export interface SalvarNotaFiscal {
  cliente: string | null;
  itens: SalvarItemNota[];
}

/** Linha do movimento de estoque gerado pela impressão. */
export interface ItemMovimentoEstoque {
  produtoId: string;
  codigo: string;
  descricao: string;
  quantidade: number;
  saldoAnterior: number;
  saldoAtual: number;
}

/** Movimento de estoque aplicado pela impressão da nota. */
export interface MovimentoEstoque {
  movimentoId: string;
  chaveIdempotencia: string;
  aplicadoEm: string;
  reprocessado: boolean;
  itens: ItemMovimentoEstoque[];
}

/** Resultado devolvido pelo endpoint de impressão. */
export interface ResultadoImpressao {
  nota: NotaFiscal;
  movimento: MovimentoEstoque;
  estoqueJaHaviaSidoBaixado: boolean;
}
