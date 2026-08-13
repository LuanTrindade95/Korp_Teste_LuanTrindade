/** Modo da falha simulada no serviço de Estoque. */
export type ModoFalha = 'Erro' | 'Lentidao';

/** Estado da simulação de falha do serviço de Estoque. */
export interface FalhaSimulada {
  habilitado: boolean;
  modo: ModoFalha;
  atrasoMs: number;
}

/** Situação de uma dependência de um serviço. */
export interface Dependencia {
  nome: string;
  status: 'Saudavel' | 'Indisponivel';
  impacto: string;
}

/** Resposta do endpoint de dependências do Faturamento. */
export interface StatusDependencias {
  servico: string;
  status: string;
  dependencias: Dependencia[];
  verificadoEm: string;
}

/** Situação consolidada de um serviço, como exibida na tela de diagnóstico. */
export interface SaudeServico {
  nome: string;
  online: boolean;
  detalhe: string;
  verificadoEm: Date;
}
