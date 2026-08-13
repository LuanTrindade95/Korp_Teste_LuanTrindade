/**
 * Configuração usada no build de produção (`ng build`).
 *
 * Os dois microsserviços são acessados diretamente pelo navegador — não há gateway
 * intermediário — então cada um tem a sua própria URL base.
 */
export const environment = {
  producao: true,
  estoqueApiUrl: 'http://localhost:5101',
  faturamentoApiUrl: 'http://localhost:5102',
};
