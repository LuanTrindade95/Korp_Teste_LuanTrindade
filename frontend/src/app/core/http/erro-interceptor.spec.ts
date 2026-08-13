import {
  HttpClient,
  HttpErrorResponse,
  provideHttpClient,
  withInterceptors,
} from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { ErroApi } from '../models/comum';
import { erroInterceptor } from './erro-interceptor';

describe('erroInterceptor', () => {
  let http: HttpClient;
  let controlador: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([erroInterceptor])),
        provideHttpClientTesting(),
      ],
    });

    http = TestBed.inject(HttpClient);
    controlador = TestBed.inject(HttpTestingController);
  });

  /** Executa uma requisição e devolve o erro já normalizado pelo interceptor. */
  function capturarErro(corpo: Record<string, unknown>, status: number): Promise<ErroApi> {
    return new Promise((resolve) => {
      http.get('/teste').subscribe({ error: (erro: ErroApi) => resolve(erro) });
      controlador.expectOne('/teste').flush(corpo, { status, statusText: 'Erro' });
    });
  }

  it('extrai código e mensagem do ProblemDetails devolvido pela API', async () => {
    const erro = await capturarErro(
      {
        title: 'Regra de negócio violada',
        detail: 'A nota 3 está fechada.',
        codigo: 'NOTA_NAO_ESTA_ABERTA',
      },
      409,
    );

    expect(erro.codigo).toBe('NOTA_NAO_ESTA_ABERTA');
    expect(erro.mensagem).toBe('A nota 3 está fechada.');
    expect(erro.status).toBe(409);
    // 4xx é decisão final: repetir daria o mesmo resultado.
    expect(erro.recuperavel).toBe(false);
  });

  it('marca erros 5xx como recuperáveis para oferecer nova tentativa', async () => {
    const erro = await capturarErro(
      { detail: 'O serviço de Estoque está indisponível.', codigo: 'ESTOQUE_INDISPONIVEL' },
      503,
    );

    expect(erro.codigo).toBe('ESTOQUE_INDISPONIVEL');
    expect(erro.recuperavel).toBe(true);
  });

  it('expõe os itens sem saldo quando o erro é SALDO_INSUFICIENTE', async () => {
    const erro = await capturarErro(
      {
        detail: 'Saldo insuficiente em estoque para um ou mais produtos.',
        codigo: 'SALDO_INSUFICIENTE',
        itens: [
          {
            produtoId: 'abc',
            codigo: 'P-005',
            descricao: 'Webcam',
            saldoDisponivel: 0,
            quantidadeSolicitada: 2,
          },
        ],
      },
      409,
    );

    expect(erro.itensSemSaldo).toHaveLength(1);
    expect(erro.itensSemSaldo?.[0].codigo).toBe('P-005');
  });

  it('usa a primeira mensagem de validação quando a API devolve erros por campo', async () => {
    const erro = await capturarErro(
      {
        title: 'Dados do produto inválidos',
        errors: { codigo: ['Informe o código do produto.'] },
      },
      400,
    );

    expect(erro.mensagem).toBe('Informe o código do produto.');
    expect(erro.camposInvalidos?.['codigo']).toEqual(['Informe o código do produto.']);
  });

  it('traduz falha de rede (status 0) em mensagem sobre serviço fora do ar', async () => {
    const erro = await new Promise<ErroApi>((resolve) => {
      http.get('/teste').subscribe({ error: (falha: ErroApi) => resolve(falha) });
      controlador
        .expectOne('/teste')
        .error(new ProgressEvent('error') as unknown as ErrorEvent, { status: 0 });
    });

    expect(erro.codigo).toBe('SERVICO_INACESSIVEL');
    expect(erro.status).toBe(0);
    expect(erro.recuperavel).toBe(true);
    expect(erro.mensagem).toContain('Estoque e Faturamento');
  });

  it('não deixa passar HttpErrorResponse cru para as telas', async () => {
    const erro = await capturarErro({ detail: 'Qualquer coisa' }, 500);

    expect(erro instanceof HttpErrorResponse).toBe(false);
    expect(typeof erro.mensagem).toBe('string');
    expect(erro.mensagem.length).toBeGreaterThan(0);
  });
});
