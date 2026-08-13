# Sistema de Emissão de Notas Fiscais

Aplicação completa de emissão de notas fiscais com controle de estoque, construída em
**arquitetura de microsserviços**: um serviço cuida do catálogo e do saldo dos produtos,
outro cuida das notas fiscais, e os dois só conversam por HTTP.

O ponto onde eles se encontram é a **impressão da nota**: o Faturamento pede ao Estoque a
baixa do saldo e, só se ela der certo, fecha o documento. Toda a complexidade interessante
do projeto está nesse encontro — resiliência quando o outro serviço cai, concorrência
quando duas notas disputam a última unidade e idempotência quando a mesma operação chega
duas vezes.

---

## Índice

- [Como rodar](#como-rodar)
- [Arquitetura](#arquitetura)
- [Funcionalidades](#funcionalidades)
- [Detalhamento técnico](#detalhamento-técnico)
  - [Ciclos de vida do Angular utilizados](#ciclos-de-vida-do-angular-utilizados)
  - [Uso de RxJS](#uso-de-rxjs)
  - [Bibliotecas utilizadas](#bibliotecas-utilizadas)
  - [Componentes visuais](#componentes-visuais)
  - [Gerenciamento de dependências no Golang](#gerenciamento-de-dependências-no-golang)
  - [Frameworks utilizados no C#](#frameworks-utilizados-no-c)
  - [Tratamento de erros e exceções no backend](#tratamento-de-erros-e-exceções-no-backend)
  - [Uso de LINQ](#uso-de-linq)
- [Requisitos obrigatórios](#requisitos-obrigatórios)
- [Requisitos opcionais](#requisitos-opcionais)
- [Testes](#testes)
- [Roteiro de demonstração](#roteiro-de-demonstração)
- [Decisões técnicas](#decisões-técnicas)
- [Estrutura de pastas](#estrutura-de-pastas)

---

## Como rodar

### Pré-requisitos

| Ferramenta | Versão usada | Observação |
|---|---|---|
| .NET SDK | 9.0 | `dotnet --version` |
| Node.js | 22.x | `node -v` |
| npm | 10.x | Instalado junto com o Node |

Não é necessário instalar banco de dados: o SQLite é criado automaticamente no primeiro
start de cada serviço.

### Opção 1 — script único (Windows)

```powershell
.\iniciar-tudo.ps1
```

Sobe os dois microsserviços e o front-end, espera todos responderem e imprime os endereços.
Para encerrar:

```powershell
.\parar-tudo.ps1
```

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
| Aplicação (Angular) | http://localhost:4200 |
| API de Estoque — Swagger | http://localhost:5101/swagger |
| API de Faturamento — Swagger | http://localhost:5102/swagger |

Ao subir pela primeira vez, o serviço de Estoque cadastra 5 produtos de exemplo para que
a aplicação já tenha o que mostrar.

---

## Arquitetura

```
                            ┌──────────────────────────────┐
                            │   Angular 21 (porta 4200)    │
                            │  Produtos · Notas · Diagnóstico
                            └───────┬──────────────┬───────┘
                     HTTP           │              │          HTTP
                ┌──────────────────-┘              └──────────────────┐
                ▼                                                     ▼
   ┌─────────────────────────┐                        ┌──────────────────────────┐
   │  Estoque.Api  (5101)    │◄───────HTTP────────────│  Faturamento.Api (5102)  │
   │                         │   baixa de saldo com   │                          │
   │  produtos + saldos      │   Idempotency-Key      │  notas fiscais           │
   │  movimentos (razão)     │   + Polly (retry,      │  numeração sequencial    │
   │  falha simulada         │     circuit breaker,   │  impressão               │
   │                         │     timeout)           │                          │
   └───────────┬─────────────┘                        └────────────┬─────────────┘
               │                                                   │
        ┌──────▼──────┐                                     ┌──────▼───────────┐
        │ estoque.db  │                                     │ faturamento.db   │
        │  (SQLite)   │                                     │    (SQLite)      │
        └─────────────┘                                     └──────────────────┘
```

**Cada serviço tem o seu próprio banco.** O Faturamento não enxerga as tabelas do Estoque:
para saber se um produto existe ou para baixar saldo, ele faz uma chamada HTTP. É o que
torna a separação real, e não apenas duas pastas no mesmo projeto.

O Faturamento guarda uma **cópia do código e da descrição** do produto dentro do item da
nota. Assim uma nota impressa continua legível mesmo que o produto seja renomeado ou
excluído depois — e a leitura da nota não depende do Estoque estar no ar.

### Fluxo da impressão

```
1. Usuário clica em "Imprimir nota fiscal"
2. Faturamento valida: a nota existe? está Aberta? tem itens?
3. Faturamento → Estoque:  POST /api/estoque/baixas
                           Idempotency-Key: <chave fixa da nota>
4. Estoque, dentro de uma transação:
      valida saldo de todos os itens  →  aplica a baixa  →  grava o movimento
5. Deu certo   →  Faturamento marca a nota como Fechada
   Deu errado  →  a nota continua Aberta e nada foi alterado
```

A ordem é deliberada: **o estoque é baixado antes de a nota ser fechada.** Se o passo 3
falhar, não existe nota fechada sem baixa. E se o passo 3 der certo mas o passo 5 falhar
(o processo cai no meio), a próxima tentativa reenvia a **mesma** chave de idempotência,
o Estoque devolve o movimento já aplicado sem debitar de novo, e a nota é finalmente
fechada. Em nenhum caminho o saldo é debitado duas vezes.

---

## Funcionalidades

### Cadastro de produtos

Código, descrição e saldo, com busca, paginação e validação. Um produto sem saldo aparece
destacado em vermelho na listagem.

### Cadastro de notas fiscais

- **Numeração sequencial** controlada por uma linha dedicada no banco com token de
  concorrência — duas notas criadas ao mesmo tempo recebem números diferentes, sem buraco
  na sequência.
- **Status Aberta ou Fechada.** Toda nota nasce Aberta.
- **Múltiplos produtos com quantidades.** Linhas repetidas do mesmo produto são somadas.
- Notas abertas podem ser editadas e excluídas; notas fechadas são imutáveis.

### Impressão de notas fiscais

- Botão em destaque na tela de detalhe da nota, e também um botão rápido em cada linha da
  listagem.
- **Indicador de processamento** enquanto a operação acontece ("Processando impressão...
  Baixando o saldo dos produtos no serviço de Estoque").
- Ao final, a nota passa para **Fechada** e a tela mostra os **saldos antes e depois** de
  cada produto.
- **Notas que não estão Abertas não podem ser impressas** — o back-end recusa com
  `NOTA_NAO_ESTA_ABERTA` e a tela explica o motivo.
- Depois de fechada, um botão gera o **documento para impressão física ou PDF** (layout
  próprio via `@media print`).

Exemplo do enunciado, verificado na aplicação: saldo anterior 10, nota usa 2 unidades,
novo saldo 8.

---

## Detalhamento técnico

### Ciclos de vida do Angular utilizados

| Ciclo de vida | Onde | Para quê |
|---|---|---|
| `ngOnInit` | `app.ts`, `produtos-page.ts`, `notas-page.ts`, `nota-form-page.ts`, `nota-detalhe-page.ts`, `diagnostico-page.ts` | Montar os fluxos reativos e disparar a carga inicial de dados. Em `app.ts`, iniciar o monitoramento de saúde dos microsserviços. |
| `ngOnDestroy` | `app.ts`, `produtos-page.ts`, `notas-page.ts`, `diagnostico-page.ts` | Cancelar assinaturas e completar os `Subject`s, evitando vazamento ao sair da tela. Em `app.ts`, parar o polling de saúde. |
| `ngAfterViewInit` | `produtos-page.ts` | Colocar o foco no campo de busca — só é possível depois que a view existe. |
| `ngOnChanges` | `shared/status-nota-chip.ts` | Derivar ícone, rótulo e cor a partir do status recebido. O componente usa `@Input()` clássico de propósito: `ngOnChanges` só dispara para inputs decorados, e o cálculo roda uma vez por mudança de valor em vez de a cada ciclo de detecção. |

Além dos quatro, o projeto usa `DestroyRef` + `takeUntilDestroyed()` em
`nota-form-page.ts` e `nota-detalhe-page.ts` — a forma moderna de amarrar uma assinatura
ao ciclo de vida do componente sem precisar declarar `ngOnDestroy` só para isso.

### Uso de RxJS

Sim, RxJS é usado como base de toda a comunicação com as APIs e do estado das telas.

| Recurso | Onde e por quê |
|---|---|
| `BehaviorSubject` + `combineLatest` | `produtos-page.ts` e `notas-page.ts`: busca, filtro de status e paginação são três fontes independentes combinadas em um único fluxo de carregamento. |
| `debounceTime` + `distinctUntilChanged` | Aplicados **só** ao texto de busca: evita uma requisição por tecla digitada, sem atrasar a troca de página. |
| `switchMap` | Descarta a resposta de uma busca anterior que ainda estava a caminho. Sem isso, uma requisição lenta poderia sobrescrever o resultado da mais recente. |
| `forkJoin` | `nota-form-page.ts` carrega catálogo e nota em paralelo; `diagnostico-page.ts` dispara **duas impressões simultâneas** no teste de concorrência; `monitor-saude.ts` consulta os dois serviços de uma vez. |
| `catchError` | Dentro de cada chamada do `forkJoin` do teste de concorrência: a falha esperada de uma impressão não pode cancelar a outra — as duas respostas precisam chegar para comparação. |
| `timer` + `switchMap` | `monitor-saude.ts`: polling de saúde a cada 15s. Se uma verificação demorar mais que o intervalo, a anterior é cancelada em vez de acumular requisições pendentes (o que um `setInterval` não faria). |
| `finalize` | Garante que indicadores de carregamento sejam desligados no sucesso, no erro e no cancelamento. |
| `tap`, `map`, `of`, `startWith` | Efeitos colaterais de estado, transformação e valores de fallback nos fluxos. |
| `Subscription` / `takeUntilDestroyed` | Encerramento determinístico das assinaturas. |

### Bibliotecas utilizadas

**Front-end**

| Biblioteca | Finalidade |
|---|---|
| Angular 21 | Framework da aplicação. Componentes standalone, rotas com `loadComponent` (lazy loading), formulários reativos e signals para estado local. |
| Angular Material 21 + CDK | Todos os componentes visuais (detalhado abaixo). |
| RxJS 7.8 | Programação reativa: fluxos de dados, composição de chamadas e cancelamento. |
| zone.js | Detecção de mudanças do Angular. |
| Vitest | Testes unitários do front-end. |
| Prettier | Formatação de código. |

**Back-end**

| Biblioteca | Finalidade |
|---|---|
| ASP.NET Core 9 (Minimal APIs) | Exposição dos endpoints HTTP dos dois serviços. |
| Entity Framework Core 9 | Acesso a dados, migrations e controle de concorrência otimista. |
| `Microsoft.EntityFrameworkCore.Sqlite` | Provider do banco. |
| `Microsoft.Extensions.Http.Resilience` (Polly v8) | Política de resiliência da chamada Faturamento → Estoque: timeout, retry com backoff exponencial e circuit breaker. |
| Swashbuckle.AspNetCore | Swagger UI para explorar e testar as APIs. |
| xUnit + `Microsoft.AspNetCore.Mvc.Testing` | Testes de integração subindo a API de verdade em memória. |

### Componentes visuais

Todos os componentes visuais vêm do **Angular Material 21** (Material 3), com tema gerado
por `mat.theme()` em `src/styles.scss`. Os componentes usados:

`mat-toolbar`, `mat-card`, `mat-table`, `mat-paginator`, `mat-form-field`, `matInput`,
`mat-select`, `mat-button` / `matIconButton`, `mat-button-toggle`, `mat-icon`,
`mat-progress-bar`, `mat-progress-spinner`, `mat-dialog`, `mat-snack-bar`,
`mat-slide-toggle`, `mat-tooltip`, `mat-divider`.

O layout ao redor deles é SCSS próprio, usando as variáveis de sistema do Material
(`--mat-sys-*`) para que cores e tipografia acompanhem o tema. As telas são responsivas
(a tabela rola horizontalmente no celular e o formulário de itens muda de grade para
empilhado).

**Estados de tela cobertos:** carregando, vazio (com mensagem diferente para "nada
cadastrado" e "nada encontrado na busca"), erro com botão de tentar novamente, sucesso e
serviço indisponível.

### Gerenciamento de dependências no Golang

**Não se aplica: o back-end foi feito em C#/.NET, não em Go.** O enunciado permitia
escolher entre Golang e C#, e a escolha foi C# — descrita em
[Decisões técnicas](#decisões-técnicas).

Para registro, o equivalente ao `go.mod`/`go.sum` aqui é o próprio `.csproj` de cada
serviço, onde as dependências entram como `PackageReference` com versão fixada, e o
`packages.lock.json`/cache do NuGet cuida da restauração determinística (`dotnet restore`).

### Frameworks utilizados no C#

- **ASP.NET Core 9** com **Minimal APIs**. Os endpoints são registrados em métodos de
  extensão por área (`ProdutosEndpoints`, `EstoqueEndpoints`, `NotasEndpoints`,
  `DiagnosticoEndpoints`), o que mantém o `Program.cs` legível e cada arquivo com uma
  responsabilidade.
- **Entity Framework Core 9** com provider SQLite, usando migrations aplicadas
  automaticamente no start.
- **Polly v8** via `Microsoft.Extensions.Http.Resilience`, integrado ao pipeline do
  `HttpClient` tipado.
- **Swashbuckle** para o Swagger.
- **xUnit** com `WebApplicationFactory` para os testes de integração.

Organização interna de cada serviço:

```
Domain/          entidades
Data/            DbContext, migrations e carga inicial
Contracts/       DTOs de entrada e saída + validação
Application/     regras de negócio
Endpoints/       rotas HTTP
Infrastructure/  erros, handler global, middleware
Integracao/      cliente HTTP do outro serviço (só no Faturamento)
```

### Tratamento de erros e exceções no backend

A regra do projeto: **o cliente nunca recebe stack trace, e sempre recebe um código de
erro estável e uma mensagem pronta para exibir.**

**1. Erros de negócio são exceções tipadas.**
`RegraDeNegocioException` carrega um código estável (`SALDO_INSUFICIENTE`,
`NOTA_NAO_ESTA_ABERTA`, `CODIGO_DUPLICADO`, ...), o status HTTP e detalhes adicionais.
Fábricas estáticas montam cada caso, então a mensagem de um erro fica em um lugar só.

**2. Um handler global traduz tudo para ProblemDetails (RFC 7807).**
`GlobalExceptionHandler` (registrado via `IExceptionHandler`) transforma qualquer exceção
em uma resposta JSON padronizada:

```json
{
  "title": "Regra de negócio violada",
  "status": 409,
  "detail": "Saldo insuficiente em estoque para um ou mais produtos.",
  "codigo": "SALDO_INSUFICIENTE",
  "itens": [
    { "codigo": "P-005", "descricao": "Webcam 1080p",
      "saldoDisponivel": 1, "quantidadeSolicitada": 5 }
  ],
  "traceId": "0HNNORHRTD49D:00000004"
}
```

Erros 5xx são registrados com `LogError` (com a exceção completa); erros 4xx com
`LogWarning`, porque são decisões esperadas do sistema e não defeitos.

**3. Falha do outro microsserviço é separada de recusa do outro microsserviço.**
No Faturamento, o cliente HTTP do Estoque distingue dois casos que o resto do sistema
trata de formas opostas:

| Situação | Exceção | Resposta ao usuário |
|---|---|---|
| Estoque fora do ar, lento, 5xx ou circuito aberto | `EstoqueIndisponivelException` | 503 — *"tente novamente em instantes"*. Vale repetir. |
| Estoque respondeu e recusou (ex.: saldo insuficiente) | `EstoqueRecusouException` | O status e o código originais são repassados. Repetir daria o mesmo resultado. |

**4. Validação de entrada não usa exceção.**
Cada DTO tem um método `Validar()` que devolve os erros por campo, e o endpoint responde
`400` com `ValidationProblem`. Erro de digitação do usuário é fluxo normal, não excepção.

**5. Concorrência e idempotência são tratadas onde acontecem.**
`DbUpdateConcurrencyException` vira retry com releitura do saldo atual; violação do índice
único da chave de idempotência vira a devolução do movimento já existente.

**No front-end**, um interceptor (`erro-interceptor.ts`) normaliza qualquer falha HTTP em
um objeto `ErroApi` com mensagem exibível, código, campos inválidos e um sinalizador de
"vale tentar de novo". Nenhuma tela precisa saber como o back-end estrutura erros.

### Uso de LINQ

Sim, LINQ é usado nas duas formas, e a diferença entre elas é intencional.

**LINQ to Entities (traduzido para SQL pelo EF Core).** Os filtros, ordenação, paginação
e projeção acontecem no banco — a listagem não traz linhas a mais nem colunas a mais:

```csharp
// ProdutoService.ListarAsync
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
    .Select(p => new ProdutoDto(p.Id, p.Codigo, p.Descricao, p.Saldo, ...))
    .ToListAsync(ct);
```

O `Select` antes do `ToListAsync` faz o EF gerar um `SELECT` só com as colunas do DTO, e o
`AsNoTracking()` evita o custo de rastrear entidades que serão apenas lidas.

**LINQ to Objects (em memória).** Usado para agregação e verificação de regras já com os
dados carregados:

```csharp
// Soma as quantidades por produto: a mesma nota pode listar o mesmo produto duas vezes
itens.GroupBy(i => i.ProdutoId)
     .ToDictionary(g => g.Key, g => g.Sum(i => i.Quantidade));

// Quais ids pedidos não existem no catálogo
ids.Except(produtos.Select(p => p.Id)).ToArray();

// Quais itens não têm saldo suficiente
produtos.Where(p => p.Saldo < itensAgregados[p.Id]).Select(...).ToList();
```

Operadores usados: `Where`, `Select`, `OrderBy`/`ThenBy`/`OrderByDescending`, `Skip`,
`Take`, `Count`, `Any`, `First`/`FirstOrDefault`, `GroupBy`, `Sum`, `ToDictionary`,
`Distinct`, `Except`, `Contains`, `SelectMany`.

---

## Requisitos obrigatórios

### 1. Arquitetura de microsserviços

Dois serviços independentes, cada um com o seu processo, sua porta, seu banco e seu
Swagger:

| Serviço | Porta | Responsabilidade |
|---|---|---|
| **Estoque** | 5101 | Produtos, saldos e o razão de movimentações. |
| **Faturamento** | 5102 | Notas fiscais, numeração e impressão. |

Não há projeto compartilhado entre eles. As poucas classes parecidas (como o handler de
exceções) são duplicadas de propósito: um serviço poder mudar o seu contrato de erro sem
recompilar o outro é o que os mantém independentes de verdade.

### 2. Tratamento de falhas

O sistema tem um **botão para derrubar o serviço de Estoque** na tela de Diagnóstico, sem
precisar matar o processo. Dois modos:

- **Erro imediato (503)** — exercita o retry e o circuit breaker.
- **Lentidão** — segura a resposta e exercita o timeout de cada tentativa.

Com a falha ligada, a política de resiliência do Faturamento entra em ação, nesta ordem
(configurável em `appsettings.json`):

```
timeout total (20s)
  └── retry (3 tentativas, backoff exponencial com jitter)
        └── circuit breaker (abre após 50% de falhas em 30s; pausa de 5s)
              └── timeout por tentativa (4s)
```

O retry cobre 5xx, 408 e falhas de rede — e **deliberadamente não cobre 4xx**: "saldo
insuficiente" é uma resposta final, repetir só geraria carga inútil.

**A recuperação é o ponto principal:** a nota permanece **Aberta**, nenhum saldo é
alterado, e o usuário recebe uma mensagem explicando o que aconteceu e o que fazer:

> O serviço de Estoque está indisponível (falha simulada ativa).
> A nota continua **Aberta** e nenhum saldo foi alterado. Assim que o serviço voltar,
> basta imprimir de novo.

Desligando a simulação, a mesma nota imprime normalmente — sem nenhum passo de correção
manual. Há ainda um aviso fixo no topo da aplicação enquanto algum serviço estiver fora do
ar, alimentado por um health check a cada 15 segundos.

> **Sobre o circuito aberto:** depois de várias falhas seguidas, o circuit breaker para de
> chamar o Estoque por 5 segundos (`Estoque:PausaCircuitoSegundos`) — é o que evita
> martelar um serviço que já se sabe fora do ar. Por isso, ao desligar a simulação e
> tentar imprimir **imediatamente**, a resposta pode ser *"O serviço de Estoque está fora
> do ar e as chamadas foram temporariamente suspensas (circuito aberto). Aguarde alguns
> segundos e tente novamente."* Isso é o comportamento correto, e não uma falha: passados
> os 5 segundos o circuito volta sozinho e a impressão funciona. Vale mostrar isso no
> vídeo — é a diferença entre um retry ingênuo e uma política de resiliência de verdade.

### 3. Conexão real com banco de dados

**SQLite** com **Entity Framework Core**, um banco por microsserviço, criado em
`backend/src/<Servico>/Data/*.db` e versionado por migrations aplicadas no start.

Os dados persistem entre reinicializações — derrubar e subir os serviços mantém produtos,
notas e movimentos. O modo **WAL** é ligado na inicialização para que leituras não travem
escritas.

---

## Requisitos opcionais

### (a) Tratamento de concorrência — implementado

**Cenário do enunciado:** produto com saldo 1 sendo usado simultaneamente por duas notas.

A proteção é **concorrência otimista** no serviço de Estoque. Como o SQLite não tem
`rowversion`, o campo `Versao` do produto é marcado como token de concorrência
(`IsConcurrencyToken()`): o EF Core inclui o valor original na cláusula `WHERE` do
`UPDATE`, e se outra transação alterou o saldo no meio do caminho, nenhuma linha é afetada
e a operação é **refeita sobre o saldo novo** — até 5 tentativas.

Resultado: uma impressão fecha a nota com saldo 1 → 0, a outra recebe
`SALDO_INSUFICIENTE` informando que o disponível é 0. **O saldo nunca fica negativo e
nenhuma venda é perdida silenciosamente.**

Há um **botão na tela de Diagnóstico que executa esse cenário do início ao fim**: ajusta o
saldo para 1, cria duas notas e dispara as duas impressões ao mesmo tempo, mostrando o
relato passo a passo. E há testes automatizados cobrindo o caso geral (5 baixas
simultâneas em um saldo 3 aplicam exatamente 3).

A numeração sequencial das notas usa a mesma técnica, em uma linha de controle dedicada:
notas criadas em paralelo recebem números diferentes e sem buraco.

### (b) Uso de Inteligência Artificial — não implementado

Não foi implementado, e a decisão é consciente: qualquer funcionalidade de IA aqui
dependeria de uma chave de API externa que não pude exercitar de ponta a ponta durante o
desenvolvimento. Preferi não entregar um caminho não verificado a entregar um botão que
talvez não funcionasse na demonstração. Os outros dois opcionais foram implementados e
estão cobertos por testes.

### (c) Idempotência — implementado

Toda baixa de estoque exige o header **`Idempotency-Key`** (sem ele, `400`). A chave tem
índice único na tabela de movimentos, então a garantia é do **banco**, e não apenas da
aplicação.

Cada nota fiscal recebe uma chave de idempotência **fixa, gerada uma única vez na criação**
(`ChaveIdempotenciaImpressao`). Toda tentativa de impressão daquela nota — retry do Polly,
duplo clique do usuário, reprocessamento depois de uma queda — chega ao Estoque com a
**mesma** chave.

Requisição repetida devolve o movimento original com `reprocessado: true`, sem debitar de
novo. E a corrida também está coberta: se duas requisições com a mesma chave chegarem ao
mesmo tempo, uma grava e a outra bate no índice único, é tratada como repetição e devolve
o mesmo movimento.

Isso não é enfeite: **sem idempotência, o retry do Polly seria capaz de baixar o estoque
duas vezes pela mesma nota.** Os dois recursos só funcionam juntos.

---

## Testes

```bash
# Backend — 31 testes de integração (sobem a API de verdade)
cd backend && dotnet test

# Front-end — testes unitários
cd frontend && npm test
```

**Estoque (17 testes)** — CRUD e validações, código duplicado, consulta em lote, baixa
sem chave de idempotência, baixa reduzindo saldo, baixa repetida sem debitar de novo,
saldo insuficiente, atomicidade (um item sem saldo cancela a baixa inteira), produto
inexistente, 5 baixas simultâneas respeitando o saldo, corrida de idempotência e a falha
simulada afetando só os endpoints de negócio.

**Faturamento (14 testes)** — numeração sequencial, numeração sob criação paralela,
produto inexistente, nota sem itens, soma de linhas repetidas, edição e exclusão de nota
aberta, impressão fechando a nota e baixando o saldo, bloqueio de reimpressão, saldo
insuficiente mantendo a nota aberta, indisponibilidade do Estoque **com verificação de que
o retry realmente aconteceu**, recuperação após o serviço voltar, chave de idempotência
constante entre tentativas e imutabilidade da nota fechada.

Os testes do Faturamento substituem o serviço de Estoque por um simulador HTTP
(`EstoqueStubHandler`) mantendo o pipeline de resiliência real — dá para provocar
indisponibilidade sob demanda e ainda contar quantas vezes o Polly tentou.

**Front-end (7 testes)** — casca da aplicação e o interceptor de erros (ProblemDetails,
5xx recuperável, itens sem saldo, erros de validação por campo e falha de rede).

---

## Roteiro de demonstração

Sugestão de sequência para o vídeo:

1. **Produtos** — cadastrar um produto, buscar, editar o saldo.
2. **Nova nota** — escolher produtos e quantidades; mostrar que a tela exibe o saldo atual
   de cada produto e avisa quando a quantidade excede o saldo.
3. **Impressão feliz** — abrir a nota, clicar em *Imprimir nota fiscal*, mostrar o
   indicador de processamento, a nota virando **Fechada** e a tabela de saldos antes/depois
   (10 → 8).
4. **Reimpressão bloqueada** — clicar de novo e mostrar que o sistema recusa.
5. **Documento** — gerar o documento para impressão/PDF.
6. **Saldo insuficiente** — criar uma nota pedindo mais do que existe e imprimir; a nota
   continua Aberta e o erro lista o saldo disponível.
7. **Diagnóstico → falha simulada** — ligar a simulação, mostrar o aviso no topo, tentar
   imprimir e mostrar o erro; desligar e imprimir a **mesma** nota com sucesso. Se tentar
   logo em seguida e a resposta falar em *circuito aberto*, é o circuit breaker na pausa
   de 5 segundos — vale mostrar e explicar; logo depois a impressão funciona.
8. **Diagnóstico → teste de concorrência** — clicar em *Executar teste* e ler o relato:
   uma impressão conclui, a outra é recusada, saldo final zero.
9. **Swagger** — mostrar as duas APIs separadas e o header `Idempotency-Key`.
10. **Testes** — rodar `dotnet test` e `npm test`.

---

## Decisões técnicas

**Por que C# e não Go?** Os dois eram aceitos. Escolhi C# por ser onde tenho mais
profundidade e por trazer, prontos e integrados, três recursos que este problema pede:
concorrência otimista no EF Core, políticas de resiliência do Polly integradas ao
`HttpClient` e um pipeline de tratamento de erros padronizado (`IExceptionHandler` +
ProblemDetails).

**Por que SQLite e não PostgreSQL/SQL Server?** O requisito é persistência física real, e
o SQLite entrega isso com um arquivo por serviço. A vantagem prática é que o projeto roda
com três comandos, sem container e sem instalação de banco — o que importa para quem vai
avaliar. Como o acesso é todo por EF Core, trocar de provider é mudar a string de conexão e
o pacote. O que o SQLite não oferece (`rowversion`) foi resolvido com um token de
concorrência inteiro, e o modo WAL é ligado no start.

**Por que Minimal APIs e não Controllers?** Menos cerimônia para APIs pequenas. Os
endpoints ficam agrupados por área em métodos de extensão, então a organização por arquivo
é a mesma que se teria com controllers.

**Por que o botão de imprimir continua habilitado quando o Estoque está fora do ar?** O
health check roda a cada 15 segundos e pode estar desatualizado — bloquear a ação com base
nele impediria uma impressão que funcionaria. A tela mostra um aviso, deixa tentar, e o
erro explica exatamente o que houve. Bloquear o botão também esconderia justamente o
comportamento de resiliência que o teste pede para demonstrar.

**Por que a nota guarda uma cópia do código e da descrição do produto?** Porque o
Faturamento não tem acesso ao banco do Estoque, e uma nota emitida precisa continuar
legível independentemente do que aconteça com o cadastro depois. É o padrão de *snapshot*
de dados entre contextos.

**Atraso simulado na impressão.** O endpoint de impressão tem um atraso configurável
(`Impressao:AtrasoSimuladoMs`, padrão 1200ms) **apenas** para que o indicador de
processamento seja visível na demonstração. Em produção o valor seria zero.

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
├─ iniciar-tudo.ps1
├─ parar-tudo.ps1
├─ CHANGELOG.md
└─ README.md
```

---

Desenvolvido por **Luan Trindade** como teste técnico.
