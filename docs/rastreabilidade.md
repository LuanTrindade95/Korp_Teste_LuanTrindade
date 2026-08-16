# Matriz de rastreabilidade

Documento de **referência**: cada item do enunciado, onde ele está implementado e como
verificar que funciona — sem precisar acreditar na palavra de ninguém.

Legenda: ✅ entregue · ⛔ não entregue (com decisão registrada)

---

## Funcionalidades

| # | Requisito do enunciado | Onde está | Como verificar |
|---|---|---|---|
| F1 | **Cadastro de produtos** com código, descrição e saldo | `Estoque.Api/Domain/Produto.cs` · `Application/ProdutoService.cs` · `Endpoints/ProdutosEndpoints.cs` · tela `frontend/src/app/features/produtos/` | Tela **Produtos** → *Novo produto*. Ou `dotnet test --filter ProdutosEndpointsTests` ✅ |
| F2 | Produto **previamente cadastrado** fica disponível para uso em notas | `Estoque.Api/Endpoints/ProdutosEndpoints.cs` (`GET /api/produtos/lote`) consumido por `Faturamento.Api/Integracao/EstoqueClient.cs` | Tela **Nova nota** → o produto cadastrado aparece no seletor, com o saldo atual ✅ |
| F3 | **Numeração sequencial** das notas | `Faturamento.Api/Domain/SequenciaNotaFiscal.cs` · `Application/NotaFiscalService.GravarComNumeracaoAsync` | Criar duas notas e conferir os números. Teste: *"Notas criadas em paralelo recebem números distintos"* ✅ |
| F4 | **Status Aberta ou Fechada**, iniciando em Aberta | `Faturamento.Api/Domain/StatusNotaFiscal.cs` · `Domain/NotaFiscal.cs` | Toda nota nova aparece com o selo **Aberta**. Teste: *"Nota criada nasce Aberta e recebe número sequencial"* ✅ |
| F5 | **Múltiplos produtos com respectivas quantidades** | `Faturamento.Api/Domain/ItemNotaFiscal.cs` · tela `features/notas/nota-form-page.ts` | Tela **Nova nota** → *Adicionar produto*. Teste: *"Linhas repetidas do mesmo produto são somadas em um único item"* ✅ |

---

## Impressão de notas fiscais

| # | Requisito do enunciado | Onde está | Como verificar |
|---|---|---|---|
| I1 | **Botão de impressão visível e intuitivo** | `features/notas/nota-detalhe-page.html` (botão principal) e `features/notas/notas-page.html` (atalho na linha) | Abrir qualquer nota Aberta: o botão *Imprimir nota fiscal* é a ação em destaque ✅ |
| I2 | **Exibir indicador de processamento** ao clicar | `features/notas/nota-detalhe-page.html` (bloco `.processando`) · `nota-detalhe-page.ts` (`imprimindo` signal) | Clicar em imprimir: aparece *"Processando impressão... Baixando o saldo dos produtos no serviço de Estoque"* por cerca de 1 segundo ✅ |
| I3 | Ao finalizar, **atualizar o status para Fechada** | `Faturamento.Api/Application/ImpressaoService.cs` | O selo muda para **Fechada** e a data de impressão aparece. Teste: *"Impressão fecha a nota e baixa o saldo no Estoque"* ✅ |
| I4 | **Não permitir impressão de nota com status diferente de Aberta** | `Application/NotaFiscalService.GarantirAberta` · `Infrastructure/RegraDeNegocioException.NotaNaoEstaAberta` | Clicar em imprimir de novo → `409 NOTA_NAO_ESTA_ABERTA`. Teste: *"Nota já fechada não pode ser impressa de novo"* ✅ |
| I5 | **Atualizar o saldo dos produtos** conforme a quantidade usada | `Estoque.Api/Application/MovimentacaoEstoqueService.AplicarAsync` | A tela mostra a tabela *saldo anterior → saldo atual*. Exemplo do enunciado (10 → 8) verificado ✅ |

---

## Requisitos obrigatórios

| # | Requisito do enunciado | Onde está | Como verificar |
|---|---|---|---|
| O1 | **Arquitetura de microsserviços** com no mínimo dois serviços | `backend/src/Estoque.Api/` (porta 5101) e `backend/src/Faturamento.Api/` (porta 5102), sem projeto compartilhado — [ADR 0003](decisoes/0003-banco-por-servico-sem-projeto-compartilhado.md) | Dois processos, dois Swaggers, dois bancos. `backend/Korp.NotaFiscal.sln` não tem projeto comum entre eles ✅ |
| O1a | Serviço de **Estoque** — controle de produtos e saldos | `backend/src/Estoque.Api/` | http://localhost:5101/swagger ✅ |
| O1b | Serviço de **Faturamento** — gestão de notas fiscais | `backend/src/Faturamento.Api/` | http://localhost:5102/swagger ✅ |
| O2 | **Cenário em que um microsserviço falha** | `Estoque.Api/Infrastructure/ChaosMiddleware.cs` + `ChaosState.cs`, acionável pela tela | Tela **Diagnóstico** → ligar *Simular falha no serviço de Estoque* ✅ |
| O2a | O sistema **se recupera** da falha | Política Polly em `Faturamento.Api/Program.cs`; a nota permanece Aberta e nada é alterado — [ADR 0006](decisoes/0006-politica-de-resiliencia.md) | Desligar a simulação e imprimir a mesma nota. Teste: *"Depois de o Estoque voltar, a mesma nota imprime normalmente"* ✅ |
| O2b | **Feedback apropriado ao usuário** sobre o erro | `Faturamento.Api/Infrastructure/GlobalExceptionHandler.cs` → `frontend/src/app/core/http/erro-interceptor.ts` → painel de erro em `nota-detalhe-page.html` | A tela mostra o motivo, confirma que a nota continua Aberta e que nenhum saldo mudou ✅ |
| O3 | **Conexão real com banco**, cadastros persistidos fisicamente | SQLite + EF Core, um banco por serviço — [ADR 0002](decisoes/0002-sqlite-como-banco.md) | `backend/src/*/Data/*.db` existe em disco; reiniciar os serviços mantém os dados ✅ |

---

## Requisitos opcionais

| # | Requisito do enunciado | Situação | Onde está / decisão |
|---|---|---|---|
| P-a | **Tratamento de concorrência** — produto com saldo 1 usado por duas notas | ✅ implementado | Concorrência otimista em `Estoque.Api/Application/MovimentacaoEstoqueService.cs` — [ADR 0005](decisoes/0005-concorrencia-otimista-com-token-de-versao.md). **Verificar:** tela **Diagnóstico** → *Executar teste*; ou teste *"Cinco baixas simultâneas de 1 unidade em um saldo 3 aplicam exatamente 3"* |
| P-b | **Uso de Inteligência Artificial** | ⛔ não implementado | Decisão registrada em [ADR 0008](decisoes/0008-nao-implementar-ia.md): dependeria de chave de API externa que não pôde ser verificada em execução |
| P-c | **Idempotência** — operações repetidas sem efeito colateral | ✅ implementado | `Idempotency-Key` com índice único em `Estoque.Api/Data/EstoqueDbContext.cs` — [ADR 0004](decisoes/0004-idempotencia-obrigatoria-na-baixa.md). **Verificar:** teste *"Baixa repetida com a mesma chave não debita o saldo de novo"* |

---

## Detalhamento técnico pedido para o vídeo

| # | Item | Resposta | Documento |
|---|---|---|---|
| D1 | Ciclos de vida do Angular utilizados | `ngOnInit`, `ngOnDestroy`, `ngAfterViewInit`, `ngOnChanges` + `DestroyRef`/`takeUntilDestroyed` | [detalhamento-tecnico → 1](detalhamento-tecnico.md#1-ciclos-de-vida-do-angular-utilizados) ✅ |
| D2 | Uso de RxJS e de que forma | Sim — base da comunicação com as APIs e do estado das telas | [detalhamento-tecnico → 2](detalhamento-tecnico.md#2-uso-de-rxjs) ✅ |
| D3 | Outras bibliotecas e finalidade | Angular Material, RxJS, Vitest, EF Core, Polly, Swashbuckle, xUnit | [detalhamento-tecnico → 3](detalhamento-tecnico.md#3-outras-bibliotecas-e-suas-finalidades) ✅ |
| D4 | Bibliotecas de componentes visuais | Angular Material 21 (Material 3) | [detalhamento-tecnico → 4](detalhamento-tecnico.md#4-bibliotecas-de-componentes-visuais) ✅ |
| D5 | Gerenciamento de dependências no Golang | Não se aplica — back-end em C#/.NET | [detalhamento-tecnico → 5](detalhamento-tecnico.md#5-gerenciamento-de-dependências-no-golang) · [ADR 0001](decisoes/0001-backend-em-csharp.md) ✅ |
| D6 | Frameworks utilizados no Golang ou C# | ASP.NET Core 9 (Minimal APIs), EF Core 9, Polly v8, Swashbuckle, xUnit | [detalhamento-tecnico → 6](detalhamento-tecnico.md#6-frameworks-utilizados-no-c) ✅ |
| D7 | Tratamento de erros e exceções no backend | Exceções tipadas → handler global → ProblemDetails com código estável | [detalhamento-tecnico → 7](detalhamento-tecnico.md#7-tratamento-de-erros-e-exceções-no-backend) ✅ |
| D8 | Uso de LINQ e de que forma | Sim — LINQ to Entities (traduzido para SQL) e LINQ to Objects (agregação) | [detalhamento-tecnico → 8](detalhamento-tecnico.md#8-uso-de-linq) ✅ |

---

## Entrega

| # | Requisito do enunciado | Situação |
|---|---|---|
| E1 | Repositório **público** no GitHub | Pendente de publicação — o repositório local está pronto na branch `main` |
| E2 | Nome `Korp_Teste_SeuNome` | `Korp_Teste_LuanTrindade` ✅ |
| E3 | Vídeo demonstrando telas, funcionalidades e detalhamento técnico | Roteiro pronto em [roteiro-demonstracao.md](roteiro-demonstracao.md); gravação a cargo do candidato |

---

## Cobertura de testes por requisito

38 testes automatizados no total. Onde cada requisito é verificado:

| Requisito | Testes que o cobrem |
|---|---|
| F1, F2 | `ProdutosEndpointsTests` — cadastro, código duplicado, dados inválidos, consulta em lote, exclusão |
| F3, F4, F5 | `NotasFiscaisTests` — numeração sequencial, criação em paralelo, status inicial, soma de linhas repetidas |
| I3, I4, I5 | `ImpressaoTests` — impressão fechando a nota e baixando o saldo, bloqueio de reimpressão, imutabilidade da nota fechada |
| O2, O2a, O2b | `ImpressaoTests` (impressão com Estoque indisponível, recuperação) · `FalhaSimuladaTests` |
| P-a (concorrência) | `BaixaEstoqueTests` (baixas simultâneas, corrida de idempotência) · `NotasFiscaisTests` (numeração em paralelo) |
| P-c (idempotência) | `BaixaEstoqueTests` (baixa repetida, corrida) · `ImpressaoTests` (mesma chave entre tentativas) |
| O2b no front-end | `erro-interceptor.spec.ts` (6 testes) |

```bash
cd backend && dotnet test     # 31 testes
cd frontend && npm test       # 7 testes
```
