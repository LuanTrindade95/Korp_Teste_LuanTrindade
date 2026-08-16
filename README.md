# Sistema de Emissão de Notas Fiscais

Aplicação completa de emissão de notas fiscais com controle de estoque, construída em
**arquitetura de microsserviços**: um serviço cuida do catálogo e do saldo dos produtos,
outro cuida das notas fiscais, e os dois só conversam por HTTP.

O ponto onde eles se encontram é a **impressão da nota**: o Faturamento pede ao Estoque a
baixa do saldo e, só se ela der certo, fecha o documento. Toda a complexidade interessante
do projeto está nesse encontro — resiliência quando o outro serviço cai, concorrência
quando duas notas disputam a última unidade e idempotência quando a mesma operação chega
duas vezes.

**Stack:** Angular 21 + Angular Material · .NET 9 (ASP.NET Core Minimal APIs) · EF Core +
SQLite · Polly · 38 testes automatizados.

---

## Índice

- [Como rodar](#como-rodar)
- [Documentação](#documentação)
- [Arquitetura](#arquitetura)
- [Funcionalidades](#funcionalidades)
- [Detalhamento técnico](#detalhamento-técnico)
- [Requisitos do enunciado](#requisitos-do-enunciado)
- [Testes](#testes)
- [Decisões técnicas](#decisões-técnicas)
- [Estrutura de pastas](#estrutura-de-pastas)

---

## Como rodar

### Pré-requisitos

| Ferramenta | Versão usada | Como conferir |
|---|---|---|
| .NET SDK | 9.0 | `dotnet --version` |
| Node.js | 22.x | `node -v` |
| npm | 10.x | `npm -v` |

**Não é necessário instalar banco de dados.** O SQLite é criado automaticamente no primeiro
start de cada serviço, com uma carga inicial de 5 produtos de exemplo.

### Opção 1 — script único (Windows)

```powershell
.\iniciar-tudo.ps1
```

Sobe os dois microsserviços e o front-end, espera todos responderem e imprime os endereços.
Para encerrar: `.\parar-tudo.ps1`

### Opção 2 — manualmente (três terminais)

```bash
cd backend/src/Estoque.Api && dotnet run --urls http://localhost:5101
```

```bash
cd backend/src/Faturamento.Api && dotnet run --urls http://localhost:5102
```

```bash
cd frontend && npm install && npm start
```

### Endereços

| O quê | Endereço |
|---|---|
| **Aplicação** | http://localhost:4200 |
| API de Estoque — Swagger | http://localhost:5101/swagger |
| API de Faturamento — Swagger | http://localhost:5102/swagger |

---

## Documentação

A documentação segue quatro padrões consolidados — **[Diátaxis](https://diataxis.fr/)** para
a taxonomia, **[C4](https://c4model.com/)** para os diagramas, **[ADR](https://adr.github.io/)**
para as decisões e *docs-as-code* para o formato. O raciocínio está em
[docs/README.md](docs/README.md).

| Documento | O que responde |
|---|---|
| **[Detalhamento técnico](docs/detalhamento-tecnico.md)** | Os 8 itens de detalhamento pedidos no enunciado, com evidência no código |
| **[Arquitetura](docs/arquitetura.md)** | Diagramas C4 e os quatro fluxos críticos em diagramas de sequência |
| **[Rastreabilidade](docs/rastreabilidade.md)** | Cada requisito do enunciado → onde está → como verificar |
| **[Decisões (ADRs)](docs/decisoes/)** | Por que cada escolha foi feita e o que foi descartado |
| **[Roteiro de demonstração](docs/roteiro-demonstracao.md)** | Sequência para gravar o vídeo, com o que dizer em cada parte |
| **[CHANGELOG](CHANGELOG.md)** | O que foi entregue e o que foi corrigido |

---

## Arquitetura

```mermaid
flowchart TB
    operador(["Operador de faturamento"])
    spa["<b>Aplicação Web</b><br/>Angular 21 · porta 4200"]
    estoque["<b>Estoque.Api</b><br/>ASP.NET Core 9 · porta 5101<br/>produtos, saldos, movimentos"]
    faturamento["<b>Faturamento.Api</b><br/>ASP.NET Core 9 · porta 5102<br/>notas fiscais, impressão"]
    dbe[("estoque.db<br/>SQLite")]
    dbf[("faturamento.db<br/>SQLite")]

    operador --> spa
    spa -->|"produtos e saldos"| estoque
    spa -->|"notas e impressão"| faturamento
    faturamento -->|"<b>baixa de saldo</b><br/>Idempotency-Key + Polly"| estoque
    estoque --> dbe
    faturamento --> dbf
```

**Cada serviço tem o seu próprio banco.** O Faturamento não enxerga as tabelas do Estoque:
para saber se um produto existe ou para baixar saldo, ele faz uma chamada HTTP. Não há
projeto compartilhado entre os dois — é o que torna a separação real, e não apenas duas
pastas no mesmo repositório.

**A ordem da impressão é deliberada:** o estoque é baixado **antes** de a nota ser fechada.
Se a baixa falhar, não existe nota fechada sem baixa. E se a baixa der certo mas a gravação
local falhar, a próxima tentativa reenvia a mesma chave de idempotência, o Estoque devolve o
movimento já aplicado sem debitar de novo, e a nota é finalmente fechada.

→ Diagramas C4 completos e os fluxos de falha, concorrência e idempotência em
**[docs/arquitetura.md](docs/arquitetura.md)**.

---

## Funcionalidades

### Cadastro de produtos

Código, descrição e saldo, com busca, paginação e validação. Produto sem saldo aparece
destacado em vermelho.

### Cadastro de notas fiscais

- **Numeração sequencial** controlada por uma linha dedicada com token de concorrência —
  duas notas criadas ao mesmo tempo recebem números diferentes, sem buraco na sequência.
- **Status Aberta ou Fechada.** Toda nota nasce Aberta.
- **Múltiplos produtos com quantidades.** Linhas repetidas do mesmo produto são somadas.
- Notas abertas podem ser editadas e excluídas; notas fechadas são imutáveis.

### Impressão de notas fiscais

- Botão em destaque no detalhe da nota, mais um atalho em cada linha da listagem.
- **Indicador de processamento** enquanto a operação acontece.
- Ao final, a nota passa para **Fechada** e a tela mostra os **saldos antes e depois**.
- **Notas que não estão Abertas não podem ser impressas** — recusa com
  `NOTA_NAO_ESTA_ABERTA` e a tela explica o motivo.
- Depois de fechada, um botão gera o **documento para impressão física ou PDF**.

Exemplo do enunciado, verificado na aplicação: saldo anterior 10, nota usa 2 unidades, novo
saldo 8.

### Diagnóstico

Tela dedicada com a saúde dos dois serviços, o **botão que derruba o serviço de Estoque**
para demonstrar o tratamento de falhas, e o **teste de concorrência** que executa o cenário
do enunciado do início ao fim.

---

## Detalhamento técnico

Os oito itens pedidos no enunciado, respondidos em uma linha. O detalhe completo, com
evidência no código, está em **[docs/detalhamento-tecnico.md](docs/detalhamento-tecnico.md)**.

| # | Item pedido | Resposta |
|---|---|---|
| 1 | Ciclos de vida do Angular | `ngOnInit`, `ngOnDestroy`, `ngAfterViewInit` e `ngOnChanges`, mais `DestroyRef` + `takeUntilDestroyed` — [detalhe](docs/detalhamento-tecnico.md#1-ciclos-de-vida-do-angular-utilizados) |
| 2 | Uso de RxJS | Sim — base de toda a comunicação com as APIs e do estado das telas: `combineLatest`, `switchMap`, `forkJoin`, `debounceTime`, `catchError`, `timer` — [detalhe](docs/detalhamento-tecnico.md#2-uso-de-rxjs) |
| 3 | Outras bibliotecas | Angular Material, RxJS, Vitest, EF Core, Polly, Swashbuckle, xUnit — [detalhe](docs/detalhamento-tecnico.md#3-outras-bibliotecas-e-suas-finalidades) |
| 4 | Componentes visuais | Angular Material 21 (Material 3), tema via `mat.theme()` — [detalhe](docs/detalhamento-tecnico.md#4-bibliotecas-de-componentes-visuais) |
| 5 | Dependências no Golang | **Não se aplica** — o back-end é C#/.NET, escolha registrada em [ADR 0001](docs/decisoes/0001-backend-em-csharp.md) — [detalhe](docs/detalhamento-tecnico.md#5-gerenciamento-de-dependências-no-golang) |
| 6 | Frameworks no C# | ASP.NET Core 9 (Minimal APIs), EF Core 9, Polly v8, Swashbuckle, xUnit — [detalhe](docs/detalhamento-tecnico.md#6-frameworks-utilizados-no-c) |
| 7 | Erros e exceções no backend | Exceções tipadas → handler global → ProblemDetails (RFC 7807) com código estável — [detalhe](docs/detalhamento-tecnico.md#7-tratamento-de-erros-e-exceções-no-backend) |
| 8 | Uso de LINQ | Sim — LINQ to Entities (traduzido para SQL) e LINQ to Objects (agregação em memória) — [detalhe](docs/detalhamento-tecnico.md#8-uso-de-linq) |

---

## Requisitos do enunciado

Verificação item a item, com o caminho no código e como conferir cada um, em
**[docs/rastreabilidade.md](docs/rastreabilidade.md)**.

### Obrigatórios

| Requisito | Situação |
|---|---|
| **Arquitetura de microsserviços** (mínimo 2) | ✅ Estoque (5101) e Faturamento (5102), processos, bancos e Swaggers separados, sem projeto compartilhado |
| **Tratamento de falhas** com recuperação e feedback | ✅ Falha simulada acionável pela tela; Polly com timeout, retry e circuit breaker; a nota permanece Aberta e o usuário recebe uma mensagem acionável |
| **Conexão real com banco de dados** | ✅ SQLite + EF Core, um banco por serviço, migrations aplicadas no start |

### Opcionais

| Requisito | Situação |
|---|---|
| **(a) Tratamento de concorrência** | ✅ Concorrência otimista com token de versão e retry sobre o saldo atual. Demonstrável pela tela de Diagnóstico e coberto por testes |
| **(b) Uso de Inteligência Artificial** | ⛔ **Não implementado** — dependeria de uma chave de API externa que não pôde ser verificada em execução. Decisão em [ADR 0008](docs/decisoes/0008-nao-implementar-ia.md) |
| **(c) Idempotência** | ✅ `Idempotency-Key` obrigatório, com índice único no banco. Requisição repetida devolve o movimento original sem debitar de novo |

---

## Testes

```bash
cd backend && dotnet test     # 31 testes de integração
cd frontend && npm test       # 7 testes unitários
```

Os testes do backend **não são unitários**: `WebApplicationFactory` sobe a API inteira em
memória, com pipeline HTTP, injeção de dependência e banco reais. Os do Faturamento
substituem o serviço de Estoque por um simulador HTTP mantendo a política de resiliência
real — dá para provocar indisponibilidade sob demanda e contar quantas vezes o Polly tentou.

| Suíte | Testes | Cobre |
|---|---|---|
| `Estoque.Api.Tests` | 17 | CRUD e validações, idempotência (incluindo corrida), atomicidade da baixa, saldo insuficiente, 5 baixas simultâneas sobre saldo 3, falha simulada |
| `Faturamento.Api.Tests` | 14 | Numeração sequencial (inclusive em paralelo), impressão fechando a nota, bloqueio de reimpressão, indisponibilidade do Estoque **com verificação de retry**, recuperação, chave de idempotência constante |
| Front-end | 7 | Casca da aplicação e normalização de erros HTTP (ProblemDetails, 5xx recuperável, itens sem saldo, validação por campo, falha de rede) |

Mapa de qual teste cobre qual requisito: [docs/rastreabilidade.md](docs/rastreabilidade.md#cobertura-de-testes-por-requisito).

---

## Decisões técnicas

Cada decisão relevante está registrada como um **ADR** — com o contexto, as consequências e
as alternativas que foram descartadas. Índice completo em
**[docs/decisoes/](docs/decisoes/)**.

| # | Decisão | Em uma linha |
|---|---|---|
| [0001](docs/decisoes/0001-backend-em-csharp.md) | Back-end em C#/.NET em vez de Go | Concorrência, resiliência e contrato de erro vêm prontos e integrados |
| [0002](docs/decisoes/0002-sqlite-como-banco.md) | SQLite como banco | Persistência real sem nenhum passo de instalação para quem for avaliar |
| [0003](docs/decisoes/0003-banco-por-servico-sem-projeto-compartilhado.md) | Banco por serviço, sem projeto compartilhado | Evita o monólito distribuído; duplicação pontual é o preço aceito |
| [0004](docs/decisoes/0004-idempotencia-obrigatoria-na-baixa.md) | Idempotência obrigatória na baixa | Sem ela, o retry seria capaz de debitar o estoque duas vezes |
| [0005](docs/decisoes/0005-concorrencia-otimista-com-token-de-versao.md) | Concorrência otimista com token de versão | O SQLite não tem `rowversion`; disputa pelo mesmo produto é rara |
| [0006](docs/decisoes/0006-politica-de-resiliencia.md) | Política de resiliência e não repetir 4xx | Falha transitória se repete; recusa de negócio, não |
| [0007](docs/decisoes/0007-botao-imprimir-sempre-habilitado.md) | Botão de imprimir habilitado com o Estoque fora do ar | Health check de 15s pode estar velho e bloquearia impressão válida |
| [0008](docs/decisoes/0008-nao-implementar-ia.md) | Não implementar o requisito opcional de IA | Dependeria de chave externa não verificável em execução |

---

## Estrutura de pastas

```
Korp_Teste_LuanTrindade/
├─ backend/
│  ├─ Korp.NotaFiscal.sln
│  ├─ src/
│  │  ├─ Estoque.Api/           # microsserviço de estoque (porta 5101)
│  │  │  ├─ Application/        # ProdutoService, MovimentacaoEstoqueService
│  │  │  ├─ Contracts/          # DTOs + validação
│  │  │  ├─ Data/               # DbContext, migrations, carga inicial
│  │  │  ├─ Domain/             # Produto, MovimentoEstoque
│  │  │  ├─ Endpoints/          # rotas HTTP
│  │  │  └─ Infrastructure/     # erros, handler global, falha simulada
│  │  └─ Faturamento.Api/       # microsserviço de faturamento (porta 5102)
│  │     ├─ Application/        # NotaFiscalService, ImpressaoService
│  │     ├─ Contracts/
│  │     ├─ Data/
│  │     ├─ Domain/             # NotaFiscal, ItemNotaFiscal, SequenciaNotaFiscal
│  │     ├─ Endpoints/
│  │     ├─ Infrastructure/
│  │     └─ Integracao/         # EstoqueClient + política de resiliência
│  └─ tests/
│     ├─ Estoque.Api.Tests/
│     └─ Faturamento.Api.Tests/
├─ frontend/
│  └─ src/app/
│     ├─ core/
│     │  ├─ api/                # ProdutosApi, NotasApi, DiagnosticoApi
│     │  ├─ http/               # interceptors de erro e carregamento
│     │  ├─ models/             # tipos compartilhados
│     │  └─ services/           # notificação, carregamento, monitor de saúde
│     ├─ features/
│     │  ├─ produtos/
│     │  ├─ notas/
│     │  └─ diagnostico/
│     └─ shared/                # chip de status, estados de lista, confirmação
├─ docs/                        # detalhamento técnico, arquitetura, ADRs, rastreabilidade
├─ iniciar-tudo.ps1
├─ parar-tudo.ps1
├─ CHANGELOG.md
└─ README.md
```

---

Desenvolvido por **Luan Trindade** como teste técnico.
