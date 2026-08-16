# Roteiro de demonstração

Documento **how-to**: a sequência para gravar o vídeo, cobrindo todas as telas,
funcionalidades e itens de detalhamento técnico pedidos no enunciado.

Cada bloco traz **o que fazer**, **o que deve acontecer** e **o que dizer**. As falas são
sugestões — o conteúdo técnico completo está em
[detalhamento técnico](detalhamento-tecnico.md).

**Duração estimada:** 12 a 15 minutos.

---

## Preparação (antes de gravar)

```powershell
.\iniciar-tudo.ps1
```

Espere as três confirmações `[OK]`. Deixe abertas, em abas separadas:

| Aba | Endereço |
|---|---|
| Aplicação | http://localhost:4200 |
| Swagger do Estoque | http://localhost:5101/swagger |
| Swagger do Faturamento | http://localhost:5102/swagger |

Confira antes de começar:

- A tela **Diagnóstico** mostra os dois serviços em verde.
- A simulação de falha está **desligada**.
- Existe pelo menos um produto com saldo 10 (o `P-003` da carga inicial serve).

> Para começar do zero: apague `backend/src/*/Data/*.db` antes de subir. Os bancos são
> recriados com a carga inicial de 5 produtos.

---

## Parte 1 — As telas (4 a 5 min)

### 1. Produtos

**Fazer:** abrir **Produtos** → *Novo produto* → cadastrar (ex.: `P-100`, "Cabo HDMI 2m",
saldo 10) → usar a busca → editar o saldo de um produto.

**Acontece:** o produto aparece na listagem; a busca filtra conforme você digita; produto
com saldo zero aparece em vermelho.

**Dizer:** *"Esta tela é servida pelo microsserviço de Estoque, na porta 5101. A busca usa
`debounceTime` e `switchMap` do RxJS — ela não dispara uma requisição por tecla, e descarta
respostas de buscas antigas que chegariam fora de ordem. A paginação é do servidor, não em
memória."*

### 2. Criar uma nota fiscal

**Fazer:** **Notas fiscais** → *Nova nota* → informar cliente → escolher um produto com
saldo 10, quantidade 2 → *Criar nota*.

**Acontece:** a nota é criada com **número sequencial** e status **Aberta**.

**Dizer:** *"O seletor mostra o saldo atual de cada produto — esse dado vem do serviço de
Estoque, por HTTP, porque o Faturamento não tem acesso ao banco do outro serviço. A
numeração é sequencial e controlada por uma linha dedicada com token de concorrência: duas
notas criadas ao mesmo tempo recebem números diferentes, sem buraco."*

> Vale mostrar rapidamente que, se a quantidade passar do saldo, a tela avisa — mas não
> bloqueia, porque quem decide sobre saldo é o Estoque, no momento da impressão.

---

## Parte 2 — Impressão, o fluxo central (3 a 4 min)

### 3. Impressão bem-sucedida

**Fazer:** abrir a nota → **Imprimir nota fiscal**.

**Acontece:** aparece *"Processando impressão... Baixando o saldo dos produtos no serviço de
Estoque"*; a nota passa para **Fechada**; surge a tabela com **saldo anterior → saldo
atual** (10 → 8).

**Dizer:** *"Este é o ponto onde os dois microsserviços se encontram. O Faturamento chama o
Estoque para baixar o saldo e só fecha a nota se a baixa der certo — nessa ordem, de
propósito: assim nunca existe nota fechada sem baixa correspondente. É exatamente o exemplo
do enunciado: saldo 10, nota de 2 unidades, saldo final 8."*

### 4. Reimpressão bloqueada

**Fazer:** clicar em imprimir de novo (ou voltar à listagem e usar o atalho da linha).

**Acontece:** o back-end recusa com **409** e a tela explica: *"A nota N está fechada.
Somente notas com status Aberta podem ser impressas ou alteradas."*

**Dizer:** *"O enunciado pede que não seja possível imprimir uma nota que não esteja Aberta.
A regra está no back-end, não só na tela — o botão sumir da interface não seria garantia
nenhuma."*

### 5. Documento da nota

**Fazer:** *Gerar documento* → mostrar a prévia de impressão do navegador → cancelar.

**Acontece:** só o documento vai para o papel; cabeçalho, menu e botões desaparecem.

**Dizer:** *"O layout de impressão é feito com `@media print`, então o mesmo componente
serve a tela e o papel/PDF."*

---

## Parte 3 — Os requisitos que dão trabalho (4 a 5 min)

### 6. Saldo insuficiente

**Fazer:** criar uma nota pedindo mais unidades do que existem → imprimir.

**Acontece:** **409 `SALDO_INSUFICIENTE`**, com a lista de qual produto faltou, quanto foi
pedido e quanto havia. **A nota continua Aberta.**

**Dizer:** *"Repare que a nota não foi fechada e nenhum saldo foi alterado. E este erro
especificamente não é repetido pela política de resiliência: falta de saldo é resposta
final, repetir daria o mesmo resultado."*

### 7. Falha do microsserviço — o requisito obrigatório 2

**Fazer:** **Diagnóstico** → ligar *Simular falha no serviço de Estoque* → observar o cartão
ficar vermelho e o aviso aparecer no topo → voltar a uma nota Aberta → **Imprimir**.

**Acontece:** depois de alguns segundos (o Polly tentando), erro **503** com: *"O serviço de
Estoque está indisponível (falha simulada ativa). A nota continua Aberta e nenhum saldo foi
alterado. Assim que o serviço voltar, basta imprimir de novo."*

**Dizer:** *"Aqui eu derrubei o serviço de Estoque sem matar o processo. O Faturamento tenta
quatro vezes com backoff exponencial, depois abre o circuito para parar de bater numa porta
fechada. O importante é o estado: a nota continua Aberta, o saldo intacto, e a mensagem diz
o que fazer."*

### 8. Recuperação

**Fazer:** desligar a simulação → imprimir a **mesma** nota.

**Acontece:** funciona normalmente, sem nenhum passo de correção manual.

> ⚠️ **Se você tentar em seguida imediatamente**, a resposta pode falar em *circuito
> aberto*. Isso é esperado: o circuit breaker fica em pausa por 5 segundos. **Mostre e
> explique** — é a diferença entre um retry ingênuo e uma política de resiliência de
> verdade. Espere 5 segundos e imprima de novo.

**Dizer:** *"A recuperação é automática. Nada precisou ser corrigido na mão — e se a baixa
tivesse sido aplicada antes da queda, a nova tentativa não debitaria o estoque duas vezes,
por causa da idempotência."*

### 9. Concorrência — requisito opcional (a)

**Fazer:** **Diagnóstico** → escolher um produto → *Executar teste*.

**Acontece:** o relato aparece passo a passo — saldo ajustado para 1, duas notas criadas,
duas impressões disparadas ao mesmo tempo, **uma conclui** (saldo 1 → 0) e **a outra é
recusada** por saldo insuficiente, com saldo final zero.

**Dizer:** *"Este é o cenário exato do enunciado: um produto com saldo 1 disputado por duas
notas. A proteção é concorrência otimista — o produto tem um campo de versão que entra no
`WHERE` do `UPDATE`. Se outra transação alterou a linha, nenhuma linha é afetada, o EF Core
avisa, e a operação é refeita sobre o saldo novo em vez de sobrescrever cegamente. O saldo
nunca fica negativo e nenhuma das duas operações some em silêncio."*

---

## Parte 4 — Detalhamento técnico (3 a 4 min)

Aqui é a parte falada. Use as **respostas curtas** de
[detalhamento técnico](detalhamento-tecnico.md) — cada item tem uma pronta para narrar.

Sugestão de ordem, mostrando o código na tela:

| Item | O que abrir |
|---|---|
| **Ciclos de vida do Angular** | `produtos-page.ts` (`ngOnInit`, `ngAfterViewInit`, `ngOnDestroy`) e `shared/status-nota-chip.ts` (`ngOnChanges`) |
| **RxJS** | o `combineLatest` + `switchMap` de `produtos-page.ts`; o `forkJoin` do teste de concorrência em `diagnostico-page.ts` |
| **Bibliotecas e componentes visuais** | `package.json` e a própria interface (tudo é Angular Material 21) |
| **Golang** | dizer que não se aplica: o back-end é C#, e a escolha está registrada como decisão |
| **Frameworks C#** | `Faturamento.Api/Program.cs` — a política do Polly aparece inteira ali |
| **Erros e exceções** | `Infrastructure/GlobalExceptionHandler.cs` e o JSON de erro que já apareceu nas telas |
| **LINQ** | `Application/ProdutoService.cs` (LINQ to Entities) e `MovimentacaoEstoqueService.cs` (LINQ to Objects) |

### 10. Swagger

**Fazer:** abrir os dois Swaggers lado a lado; em `POST /api/estoque/baixas`, mostrar o
header **`Idempotency-Key`**.

**Dizer:** *"São duas APIs separadas, cada uma com o seu Swagger e o seu banco. Este header é
obrigatório: a chave tem índice único na tabela de movimentos, então a mesma baixa chegando
duas vezes é aplicada uma vez só. Sem isso, o retry que eu mostrei antes seria capaz de
debitar o estoque em dobro."*

### 11. Testes

**Fazer:**

```bash
cd backend && dotnet test
cd frontend && npm test
```

**Acontece:** 31 testes no backend e 7 no front-end, todos passando.

**Dizer:** *"Os testes do backend não são unitários: eles sobem a API inteira em memória,
com o pipeline HTTP e o banco reais. O do Faturamento substitui o serviço de Estoque por um
simulador, mantendo a política de resiliência de verdade — dá para provocar
indisponibilidade e contar quantas vezes o Polly tentou."*

---

## Fechamento

Vale mencionar, em 30 segundos:

- **O que ficou de fora e por quê:** o requisito opcional de IA, por depender de uma chave
  de API externa que não daria para verificar em execução — decisão registrada em
  [ADR 0008](decisoes/0008-nao-implementar-ia.md).
- **A documentação:** o repositório tem `docs/` com o detalhamento técnico, a arquitetura em
  diagramas C4, a matriz de rastreabilidade requisito→código e os oito ADRs com as decisões
  e as alternativas descartadas.

---

## Checklist antes de publicar o vídeo

- [ ] As três telas apareceram: Produtos, Notas Fiscais e Diagnóstico
- [ ] O indicador de processamento da impressão ficou visível
- [ ] O saldo mudando (10 → 8) apareceu na tela
- [ ] A recusa de reimpressão foi mostrada
- [ ] A falha do microsserviço foi provocada, explicada e recuperada
- [ ] O teste de concorrência rodou até o fim
- [ ] Os oito itens do detalhamento técnico foram respondidos em voz
- [ ] Os testes automatizados foram executados na tela
