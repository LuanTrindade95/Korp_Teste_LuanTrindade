# Detalhamento técnico

Documento de **referência**: responde, um a um, os itens de detalhamento técnico pedidos no
enunciado. Cada item traz uma **resposta curta** (adequada para narrar no vídeo), **onde
conferir no código** e o **detalhe** para quem quiser aprofundar.

O *porquê* de cada escolha está em [decisões](decisoes/); a visão de conjunto está em
[arquitetura](arquitetura.md).

| # | Item pedido | Resposta em uma linha |
|---|---|---|
| 1 | [Ciclos de vida do Angular](#1-ciclos-de-vida-do-angular-utilizados) | `ngOnInit`, `ngOnDestroy`, `ngAfterViewInit` e `ngOnChanges`, mais `DestroyRef` + `takeUntilDestroyed` |
| 2 | [Uso de RxJS](#2-uso-de-rxjs) | Sim — base de toda a comunicação com as APIs e do estado das telas |
| 3 | [Outras bibliotecas](#3-outras-bibliotecas-e-suas-finalidades) | Angular Material, RxJS, Vitest, EF Core, Polly, Swashbuckle, xUnit |
| 4 | [Componentes visuais](#4-bibliotecas-de-componentes-visuais) | Angular Material 21 (Material 3), tema via `mat.theme()` |
| 5 | [Dependências no Golang](#5-gerenciamento-de-dependências-no-golang) | Não se aplica — o back-end é C#/.NET |
| 6 | [Frameworks no C#](#6-frameworks-utilizados-no-c) | ASP.NET Core 9 (Minimal APIs), EF Core 9, Polly v8, Swashbuckle, xUnit |
| 7 | [Erros e exceções no backend](#7-tratamento-de-erros-e-exceções-no-backend) | Exceções tipadas → handler global → ProblemDetails com código estável |
| 8 | [Uso de LINQ](#8-uso-de-linq) | Sim — LINQ to Entities (vira SQL) e LINQ to Objects (agregação em memória) |

---

## 1. Ciclos de vida do Angular utilizados

> **Resposta curta para o vídeo:** usei quatro ciclos de vida — `ngOnInit` para montar os
> fluxos reativos e carregar dados, `ngOnDestroy` para cancelar as assinaturas ao sair da
> tela, `ngAfterViewInit` onde eu preciso da view já existir, e `ngOnChanges` em um
> componente de apresentação. Além deles, uso `DestroyRef` com `takeUntilDestroyed`, que é
> a forma moderna de amarrar uma assinatura ao ciclo de vida do componente.

### `ngOnInit`

**Onde:** `frontend/src/app/app.ts`, `features/produtos/produtos-page.ts`,
`features/notas/notas-page.ts`, `features/notas/nota-form-page.ts`,
`features/notas/nota-detalhe-page.ts`, `features/diagnostico/diagnostico-page.ts`

Monta os fluxos reativos e dispara a carga inicial. É o lugar certo porque as dependências
já foram injetadas e os `@Input()` já estão preenchidos, mas nada foi renderizado ainda —
então não há trabalho desperdiçado se a tela for destruída antes.

Em `app.ts` ele também liga o monitoramento de saúde dos dois microsserviços.

### `ngOnDestroy`

**Onde:** `app.ts`, `produtos-page.ts`, `notas-page.ts`, `diagnostico-page.ts`

Cancela as assinaturas e completa os `Subject`s. Sem isso, um fluxo montado em `ngOnInit`
continuaria rodando depois de a tela sair — vazamento de memória e requisições fantasma.
Em `app.ts` ele para o polling de saúde.

```ts
// produtos-page.ts
ngOnDestroy(): void {
  this.assinatura?.unsubscribe();
  this.busca$.complete();
  this.paginacao$.complete();
  this.recarregar$.complete();
}
```

### `ngAfterViewInit`

**Onde:** `frontend/src/app/features/produtos/produtos-page.ts`

Coloca o foco no campo de busca. Só funciona aqui: em `ngOnInit` o elemento do DOM ainda
não existe, e `viewChild()` devolveria `undefined`.

### `ngOnChanges`

**Onde:** `frontend/src/app/shared/status-nota-chip.ts`

Deriva ícone, rótulo e cor a partir do status recebido pelo `@Input()`.

Este componente usa `@Input()` clássico **de propósito**, e não o `input()` baseado em
signal: `ngOnChanges` só é disparado por inputs decorados. O ganho é que a derivação roda
uma vez **por mudança de valor**, e não a cada ciclo de detecção de mudanças, como
aconteceria se o cálculo estivesse no template.

```ts
@Input({ required: true }) status!: StatusNotaFiscal;

ngOnChanges(): void {
  const fechada = this.status === 'Fechada';
  this.icone = fechada ? 'task_alt' : 'drafts';
  this.rotulo = fechada ? 'Fechada' : 'Aberta';
  this.classe = fechada ? 'fechada' : 'aberta';
}
```

### `DestroyRef` + `takeUntilDestroyed()`

**Onde:** `features/notas/nota-form-page.ts`, `features/notas/nota-detalhe-page.ts`

A alternativa moderna ao par "guardar `Subscription` + declarar `ngOnDestroy`". A assinatura
é encerrada junto com o componente sem precisar de nenhum dos dois:

```ts
this.rota.paramMap
  .pipe(switchMap(...), takeUntilDestroyed(this.destroyRef))
  .subscribe(...);
```

---

## 2. Uso de RxJS

> **Resposta curta para o vídeo:** sim, o RxJS é a base de toda a comunicação com as APIs e
> do estado das telas. Os dois usos que eu destacaria são o `switchMap` na busca — que
> descarta respostas antigas que chegariam fora de ordem — e o `forkJoin` no teste de
> concorrência, que dispara duas impressões ao mesmo tempo de propósito.

| Recurso | Onde | Por quê |
|---|---|---|
| `BehaviorSubject` + `combineLatest` | `produtos-page.ts`, `notas-page.ts` | Busca, filtro de status e paginação são três fontes independentes. `combineLatest` as junta em um único fluxo de carregamento, em vez de três caminhos que precisariam se coordenar na mão. |
| `debounceTime` + `distinctUntilChanged` | `produtos-page.ts`, `notas-page.ts` | Aplicados **só** ao texto de busca, e não ao fluxo inteiro: evita uma requisição por tecla digitada sem atrasar a troca de página em 300ms. |
| `switchMap` | `produtos-page.ts`, `notas-page.ts`, `nota-form-page.ts`, `nota-detalhe-page.ts`, `monitor-saude.ts` | Cancela a requisição anterior quando chega uma nova. Sem ele, uma busca lenta poderia responder **depois** de uma busca mais recente e sobrescrever o resultado correto. |
| `forkJoin` | `nota-form-page.ts`, `diagnostico-page.ts`, `monitor-saude.ts` | Espera várias chamadas em paralelo: catálogo + nota no formulário; saúde dos dois serviços; e as **duas impressões simultâneas** do teste de concorrência. |
| `catchError` | `diagnostico-page.ts`, `erro-interceptor.ts`, `diagnostico-api.ts` | No teste de concorrência ele fica **dentro** de cada chamada do `forkJoin`: a falha esperada de uma impressão não pode cancelar a outra — as duas respostas precisam chegar para comparação. |
| `timer` + `switchMap` | `core/services/monitor-saude.ts` | Polling de saúde a cada 15s. Se uma verificação demorar mais que o intervalo, a anterior é cancelada em vez de acumular requisições pendentes — que é exatamente o que um `setInterval` faria de errado. |
| `finalize` | `nota-detalhe-page.ts`, `notas-page.ts`, `produto-form-dialog.ts`, `carregando-interceptor.ts` | Desliga indicadores de carregamento no sucesso, no erro **e** no cancelamento. |
| `startWith`, `tap`, `map`, `of` | vários | Valor inicial em fluxos de recarga, efeitos de estado, transformação e fallback. |
| `Subscription`, `takeUntilDestroyed` | vários | Encerramento determinístico das assinaturas. |

**Exemplo — o fluxo de listagem** (`produtos-page.ts`):

```ts
combineLatest([
  this.busca$.pipe(debounceTime(300), distinctUntilChanged()),
  this.paginacao$,
  this.recarregar$.pipe(startWith(undefined)),
])
  .pipe(
    tap(() => this.carregando.set(true)),
    switchMap(([busca, paginacao]) =>
      this.api.listar(busca, paginacao.pagina, paginacao.tamanho).pipe(
        catchError((falha: ErroApi) => { this.erro.set(falha); return of(paginaVazia); }),
      ),
    ),
    tap(() => this.carregando.set(false)),
  )
  .subscribe((pagina) => { /* ... */ });
```

O `catchError` está **dentro** do `switchMap` de propósito: se ficasse fora, o primeiro erro
encerraria o fluxo e a tela pararia de responder a novas buscas.

---

## 3. Outras bibliotecas e suas finalidades

### Front-end

| Biblioteca | Versão | Finalidade |
|---|---|---|
| **Angular** | 21 | Framework da aplicação: componentes standalone, rotas com `loadComponent` (lazy loading), formulários reativos e signals para estado local. |
| **Angular Material + CDK** | 21 | Biblioteca de componentes visuais — ver [item 4](#4-bibliotecas-de-componentes-visuais). |
| **RxJS** | 7.8 | Programação reativa — ver [item 2](#2-uso-de-rxjs). |
| **zone.js** | 0.16 | Detecção de mudanças do Angular. |
| **Vitest** | 4 | Testes unitários do front-end (é o runner padrão do Angular 21). |
| **Prettier** | 3 | Formatação consistente do código. |

### Back-end

| Biblioteca | Versão | Finalidade |
|---|---|---|
| **ASP.NET Core** | 9 | Hospedagem HTTP e Minimal APIs. |
| **Entity Framework Core** | 9 | Acesso a dados, migrations e concorrência otimista. |
| **Microsoft.EntityFrameworkCore.Sqlite** | 9 | Provider do banco. |
| **Microsoft.Extensions.Http.Resilience** (Polly v8) | 9 | Política de resiliência da chamada Faturamento → Estoque: timeout, retry com backoff e circuit breaker. |
| **Swashbuckle.AspNetCore** | 7.2 | Swagger UI para explorar e testar as APIs. |
| **xUnit** | 2.9 | Framework de testes. |
| **Microsoft.AspNetCore.Mvc.Testing** | 9 | Sobe a API de verdade em memória nos testes de integração. |

Todas as versões estão fixadas nos `.csproj` e no `package.json` — ver
[item 5](#5-gerenciamento-de-dependências-no-golang).

---

## 4. Bibliotecas de componentes visuais

> **Resposta curta para o vídeo:** todos os componentes visuais vêm do Angular Material 21,
> na versão Material 3, com tema gerado pelo `mat.theme()`. O layout em volta é SCSS meu,
> usando as variáveis de sistema do Material para acompanhar o tema.

**Biblioteca:** [Angular Material](https://material.angular.dev/) 21 (Material Design 3) +
Angular CDK.

**Tema:** gerado por `mat.theme()` em `frontend/src/styles.scss`, com paleta *azure*. O
layout próprio usa as variáveis de sistema (`--mat-sys-primary`, `--mat-sys-error`,
`--mat-sys-on-surface-variant`, ...), então cor e tipografia acompanham o tema em vez de
serem valores fixos espalhados pelo SCSS.

**Componentes usados:**

| Componente | Onde aparece |
|---|---|
| `mat-toolbar` | barra superior da aplicação |
| `mat-card` | todos os blocos de conteúdo |
| `mat-table` | produtos, notas, itens da nota e movimentos de estoque |
| `mat-paginator` | paginação de produtos e notas (servidor, não em memória) |
| `mat-form-field` + `matInput` | busca, cliente, quantidade, código, descrição, saldo |
| `mat-select` | escolha de produto e do modo de falha |
| `mat-button` / `matIconButton` | ações em geral |
| `mat-button-toggle` | filtro de status das notas |
| `mat-icon` | ícones (Material Icons) |
| `mat-progress-bar` | indicador global de requisições em andamento |
| `mat-progress-spinner` | indicador de processamento da impressão |
| `mat-dialog` | cadastro de produto e confirmações |
| `mat-snack-bar` | mensagens de sucesso, informação e erro |
| `mat-slide-toggle` | liga/desliga a falha simulada |
| `mat-tooltip` | explicação de ações e de botões desabilitados |
| `mat-divider` | separação no documento da nota |

**Responsividade e estados de tela.** As telas se adaptam ao celular (a tabela rola
horizontalmente; o formulário de itens muda de grade para empilhado) e todas as listagens
cobrem os quatro estados: **carregando**, **vazio** — com mensagem diferente para "nada
cadastrado" e "nada encontrado na busca" —, **erro com botão de tentar novamente** e
**sucesso**. O componente que padroniza isso é `frontend/src/app/shared/estado-lista.ts`.

---

## 5. Gerenciamento de dependências no Golang

> **Resposta curta para o vídeo:** não se aplica, porque o back-end foi feito em C#/.NET. O
> enunciado permitia Golang ou C#, e a escolha por C# está registrada como decisão.

O enunciado marca este item como "*se aplicável*" e permite escolher entre Golang e C#. A
escolha foi C# — o raciocínio, com as alternativas consideradas, está em
[ADR 0001 — Backend em C#/.NET em vez de Go](decisoes/0001-backend-em-csharp.md).

**O equivalente no ecossistema .NET**, para efeito de comparação:

| Go | .NET | Onde neste projeto |
|---|---|---|
| `go.mod` | `.csproj` com `PackageReference` e versão fixada | `backend/src/Estoque.Api/Estoque.Api.csproj`, `backend/src/Faturamento.Api/Faturamento.Api.csproj` |
| `go.sum` | `project.assets.json` gerado pelo restore (e `packages.lock.json` quando se quer o lock versionado) | `obj/` de cada projeto, não versionado |
| `go mod download` | `dotnet restore` (implícito no `build`/`run`) | — |
| Módulos por repositório | Pacotes NuGet | — |

Todas as dependências estão com **versão exata** nos `.csproj`, e nenhuma usa faixa aberta
— duas máquinas diferentes restauram exatamente o mesmo conjunto.

---

## 6. Frameworks utilizados no C#

> **Resposta curta para o vídeo:** ASP.NET Core 9 com Minimal APIs, Entity Framework Core 9
> com SQLite, Polly v8 para a resiliência entre os microsserviços, Swashbuckle para o
> Swagger e xUnit com WebApplicationFactory para os testes de integração.

### ASP.NET Core 9 — Minimal APIs

Os endpoints são registrados em **métodos de extensão por área**, não em um `Program.cs`
gigante:

| Arquivo | Rotas |
|---|---|
| `backend/src/Estoque.Api/Endpoints/ProdutosEndpoints.cs` | `/api/produtos` |
| `backend/src/Estoque.Api/Endpoints/EstoqueEndpoints.cs` | `/api/estoque` |
| `backend/src/Estoque.Api/Endpoints/DiagnosticoEndpoints.cs` | `/api/diagnostico` |
| `backend/src/Faturamento.Api/Endpoints/NotasEndpoints.cs` | `/api/notas` |
| `backend/src/Faturamento.Api/Endpoints/DiagnosticoEndpoints.cs` | `/health`, `/api/diagnostico` |

A organização por arquivo é a mesma que se teria com Controllers — sem a cerimônia de
herdar de `ControllerBase` e decorar cada método com atributos.

### Entity Framework Core 9

Provider SQLite, migrations aplicadas automaticamente no start
(`Data/DatabaseInitializer.cs` de cada serviço) e **concorrência otimista** via
`IsConcurrencyToken()` — ver [item 8](#8-uso-de-linq) para o uso de LINQ e
[ADR 0005](decisoes/0005-concorrencia-otimista-com-token-de-versao.md) para a decisão.

### Polly v8 (via `Microsoft.Extensions.Http.Resilience`)

Integrado ao pipeline do `HttpClient` tipado, configurado em
`backend/src/Faturamento.Api/Program.cs`:

```
timeout total (20s)
  └── retry (3 tentativas, backoff exponencial com jitter)
        └── circuit breaker (50% de falhas em 30s; pausa de 5s)
              └── timeout por tentativa (4s)
```

A ordem importa: a primeira estratégia registrada é a mais externa. Todos os valores são
configuráveis em `appsettings.json` (seção `Estoque`) e mapeados por
`Integracao/EstoqueOptions.cs`.

### Swashbuckle.AspNetCore

Swagger UI em `/swagger` nos dois serviços, com título, versão e descrição por endpoint
(`.WithSummary(...)`).

### xUnit + `Microsoft.AspNetCore.Mvc.Testing`

Os testes são **de integração, não unitários**: `WebApplicationFactory` sobe a API inteira
em memória — pipeline HTTP, injeção de dependência, EF Core e banco reais —, trocando apenas
o arquivo do banco e, no Faturamento, o serviço de Estoque por um simulador HTTP
(`backend/tests/Faturamento.Api.Tests/EstoqueStubHandler.cs`).

### Organização interna de cada serviço

```
Domain/          entidades e regras invariantes
Data/            DbContext, migrations, carga inicial
Contracts/       DTOs de entrada e saída + validação
Application/     regras de negócio (serviços)
Endpoints/       rotas HTTP
Infrastructure/  exceções, handler global, middleware
Integracao/      cliente HTTP do outro serviço (só no Faturamento)
```

---

## 7. Tratamento de erros e exceções no backend

> **Resposta curta para o vídeo:** a regra é que o cliente nunca recebe stack trace e sempre
> recebe um código de erro estável com uma mensagem pronta para exibir. Erros de negócio são
> exceções tipadas, um handler global converte tudo para ProblemDetails, e a validação de
> entrada nem usa exceção — erro de digitação do usuário é fluxo normal.

### Camada 1 — Erros de negócio são exceções tipadas

**Onde:** `Infrastructure/RegraDeNegocioException.cs` (nos dois serviços)

Carrega um **código estável**, o status HTTP e detalhes adicionais. Fábricas estáticas
montam cada caso, então a mensagem de um erro existe em um lugar só:

```csharp
public static RegraDeNegocioException SaldoInsuficiente(IReadOnlyList<object> itens) => new(
    "SALDO_INSUFICIENTE",
    "Saldo insuficiente em estoque para um ou mais produtos.",
    StatusCodes.Status409Conflict,
    new Dictionary<string, object?> { ["itens"] = itens });
```

Códigos existentes: `PRODUTO_NAO_ENCONTRADO`, `CODIGO_DUPLICADO`, `SALDO_INSUFICIENTE`,
`CONFLITO_CONCORRENCIA`, `NOTA_NAO_ENCONTRADA`, `NOTA_NAO_ESTA_ABERTA`, `NOTA_SEM_ITENS`,
`ESTOQUE_INDISPONIVEL`.

### Camada 2 — Handler global converte tudo para ProblemDetails (RFC 7807)

**Onde:** `Infrastructure/GlobalExceptionHandler.cs` (nos dois serviços), registrado via
`IExceptionHandler`

```json
{
  "title": "Regra de negócio violada",
  "status": 409,
  "detail": "Saldo insuficiente em estoque para um ou mais produtos.",
  "itens": [
    { "produtoId": "4e6f...", "codigo": "P-005", "descricao": "Webcam 1080p",
      "saldoDisponivel": 1, "quantidadeSolicitada": 5 }
  ],
  "codigo": "SALDO_INSUFICIENTE",
  "traceId": "0HNNORHRTD49D:00000004"
}
```

Detalhes que importam:

- O campo `codigo` é gravado **por último**, depois dos detalhes — assim nenhum detalhe
  consegue sobrescrever o contrato de erro. Isso não é teórico: era um bug real, encontrado
  pelos testes, em que o detalhe `codigo` do produto sobrescrevia o código do erro.
- **5xx são registrados com `LogError`** e a exceção completa; **4xx com `LogWarning`**,
  porque são decisões esperadas do sistema e não defeitos. Alarme para tudo é alarme para
  nada.
- O `traceId` sai na resposta, então um erro relatado pelo usuário é localizável no log.

### Camada 3 — Falha do outro serviço ≠ recusa do outro serviço

**Onde:** `backend/src/Faturamento.Api/Infrastructure/EstoqueExceptions.cs` e
`Integracao/EstoqueClient.cs`

| Situação | Exceção | Resposta | Vale repetir? |
|---|---|---|---|
| Estoque fora do ar, lento, 5xx ou circuito aberto | `EstoqueIndisponivelException` | 503 `ESTOQUE_INDISPONIVEL` | **Sim** — "tente de novo em instantes" |
| Estoque respondeu e recusou (ex.: saldo insuficiente) | `EstoqueRecusouException` | Status e código originais repassados | **Não** — repetir daria o mesmo resultado |

Essa distinção é o que permite ao front-end dizer coisas diferentes ao usuário, e é a mesma
razão pela qual o retry do Polly cobre 5xx mas **não** cobre 4xx.

### Camada 4 — Validação de entrada não usa exceção

**Onde:** `Contracts/*.cs`, método `Validar()` de cada DTO

Devolve um dicionário de erros por campo, e o endpoint responde `400` com
`Results.ValidationProblem(...)`. Erro de digitação do usuário é fluxo normal, não
excepcional — usar exceção aqui pagaria o custo de stack unwinding no caminho mais comum.

### Camada 5 — Concorrência e idempotência tratadas onde acontecem

**Onde:** `backend/src/Estoque.Api/Application/MovimentacaoEstoqueService.cs`

- `DbUpdateConcurrencyException` → limpa o rastreamento, relê o saldo atual e refaz a
  operação (até 5 tentativas).
- Violação do índice único da chave de idempotência (`SqliteErrorCode 19`) → é uma corrida
  entre duas requisições com a mesma chave: devolve o movimento que a outra acabou de
  gravar.

### No front-end

**Onde:** `frontend/src/app/core/http/erro-interceptor.ts`

Um interceptor normaliza **qualquer** falha HTTP em um objeto `ErroApi` com mensagem
exibível, código, campos inválidos, itens sem saldo e um sinalizador `recuperavel`. Nenhuma
tela precisa saber como o back-end estrutura erros — e `status: 0` (serviço inacessível)
vira uma mensagem específica em vez de um erro genérico.

Coberto por testes em `frontend/src/app/core/http/erro-interceptor.spec.ts`.

---

## 8. Uso de LINQ

> **Resposta curta para o vídeo:** sim, nas duas formas. LINQ to Entities nas consultas, que
> o EF Core traduz para SQL — filtro, ordenação, paginação e projeção acontecem no banco. E
> LINQ to Objects para agregação em memória, depois que os dados já foram carregados. A
> diferença entre as duas é intencional: o que dá para empurrar para o banco, eu empurro.

### LINQ to Entities — traduzido para SQL

**Onde:** `backend/src/Estoque.Api/Application/ProdutoService.cs`,
`MovimentacaoEstoqueService.cs`, `backend/src/Faturamento.Api/Application/NotaFiscalService.cs`

```csharp
var consulta = db.Produtos.AsNoTracking().AsQueryable();

if (!string.IsNullOrWhiteSpace(busca))
{
    consulta = consulta.Where(p =>
        EF.Functions.Like(p.Codigo, $"%{termo}%") ||
        EF.Functions.Like(p.Descricao, $"%{termo}%"));
}

var total = await consulta.CountAsync(ct);

var itens = await consulta
    .OrderBy(p => p.Descricao)
    .ThenBy(p => p.Codigo)
    .Skip((paginaAtual - 1) * tamanho)
    .Take(tamanho)
    .Select(p => new ProdutoDto(p.Id, p.Codigo, p.Descricao, p.Saldo, p.Versao, p.CriadoEm, p.AtualizadoEm))
    .ToListAsync(ct);
```

Três detalhes deliberados:

- **`Select` antes do `ToListAsync`** — a projeção acontece no banco, e o `SELECT` gerado
  traz só as colunas do DTO.
- **`AsNoTracking()`** — leitura pura não paga o custo de rastreamento do EF.
- **A consulta é composta antes de ser executada** — `Where`, `OrderBy`, `Skip` e `Take`
  vão todos para o mesmo `SELECT`; nada é trazido para a memória para ser filtrado depois.

Em `NotaFiscalService.ListarAsync` o mesmo padrão inclui um filtro que aceita número **ou**
nome do cliente na mesma caixa de busca.

### LINQ to Objects — agregação em memória

**Onde:** `MovimentacaoEstoqueService.cs`, `NotaFiscalService.cs`

```csharp
// Soma as quantidades por produto: a mesma nota pode listar o mesmo produto duas vezes
itens.GroupBy(i => i.ProdutoId)
     .ToDictionary(g => g.Key, g => g.Sum(i => i.Quantidade));

// Quais ids pedidos não existem no catálogo
ids.Except(produtos.Select(p => p.Id)).ToArray();

// Quais itens não têm saldo suficiente (com os dados do erro já montados)
produtos.Where(p => p.Saldo < itensAgregados[p.Id])
        .Select(p => (object)new { produtoId = p.Id, codigo = p.Codigo, saldoDisponivel = p.Saldo, ... })
        .ToList();
```

Aqui os dados **já estão** em memória — carregados por uma única consulta — então agregar
com LINQ to Objects é o caminho certo. O erro seria o inverso: trazer o catálogo inteiro
para filtrar em memória o que o banco filtraria melhor.

### Operadores utilizados

`Where` · `Select` · `OrderBy` / `ThenBy` / `OrderByDescending` · `Skip` · `Take` ·
`Count` / `CountAsync` · `Any` / `AnyAsync` · `FirstOrDefault` / `FirstOrDefaultAsync` ·
`GroupBy` · `Sum` · `ToDictionary` · `ToList` / `ToArray` / `ToListAsync` · `Distinct` ·
`Except` · `Contains`

As variantes `...Async` são as do EF Core: mesma semântica de LINQ, execução assíncrona
contra o banco.

Também nos testes, para verificar resultados de execuções paralelas — por exemplo, contar
quantas das cinco baixas simultâneas foram aceitas em
`backend/tests/Estoque.Api.Tests/BaixaEstoqueTests.cs`.
