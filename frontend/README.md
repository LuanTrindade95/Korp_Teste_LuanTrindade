# Front-end — Sistema de Emissão de Notas Fiscais

Aplicação Angular 21 com Angular Material. **A documentação completa do projeto (como
rodar, arquitetura e detalhamento técnico) está no [README da raiz](../README.md).**

## Comandos

```bash
npm install     # instala as dependências
npm start       # dev server em http://localhost:4200
npm run build   # build de produção em dist/
npm test        # testes unitários (Vitest)
```

## Configuração das APIs

Os endereços dos dois microsserviços ficam em `src/environments/`:

| Arquivo | Usado em |
|---|---|
| `environment.development.ts` | `npm start` |
| `environment.ts` | `npm run build` |

```ts
export const environment = {
  producao: false,
  estoqueApiUrl: 'http://localhost:5101',
  faturamentoApiUrl: 'http://localhost:5102',
};
```

Se mudar as portas dos serviços, ajuste aqui e também a lista de origens permitidas no
CORS (`Cors:Origens` no `appsettings.json` de cada API).

## Organização

```
src/app/
├─ core/
│  ├─ api/        clientes HTTP das duas APIs
│  ├─ http/       interceptors de erro e de carregamento
│  ├─ models/     tipos compartilhados
│  └─ services/   notificação, carregamento e monitor de saúde
├─ features/
│  ├─ produtos/   cadastro de produtos
│  ├─ notas/      listagem, formulário e detalhe/impressão da nota
│  └─ diagnostico/ saúde dos serviços, falha simulada e teste de concorrência
└─ shared/        componentes reutilizáveis
```
