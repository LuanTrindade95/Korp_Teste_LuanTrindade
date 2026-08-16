# ADR 0005 — Concorrência otimista com token de versão

- **Status:** Aceita
- **Data:** 2026-08-13
- **Relacionada:** [ADR 0002 — SQLite como banco](0002-sqlite-como-banco.md)

## Contexto

O requisito opcional (a) do enunciado descreve o cenário: **produto com saldo 1 sendo
utilizado simultaneamente por duas notas**.

Sem proteção, as duas operações leem saldo 1, as duas concluem que há saldo suficiente e as
duas gravam saldo 0 — o clássico *lost update*. O resultado é uma venda a mais do que existe
em estoque, sem nenhum erro visível.

O SQLite **não tem `rowversion`**, então o mecanismo nativo que o EF Core usaria em SQL
Server não está disponível ([ADR 0002](0002-sqlite-como-banco.md)).

## Decisão

**Concorrência otimista** com um campo inteiro `Versao` marcado como token de concorrência:

```csharp
e.Property(p => p.Versao).IsConcurrencyToken();
```

O EF Core passa a incluir o valor **original** na cláusula `WHERE` do `UPDATE`. Se outra
transação já alterou a linha, nenhuma linha é afetada e o EF lança
`DbUpdateConcurrencyException`.

Ao capturar essa exceção, o serviço **descarta o estado em memória, relê o saldo atual e
refaz a validação** — até 5 tentativas. A operação não é sobrescrita nem repetida às cegas:
ela é reavaliada contra a realidade nova.

A mesma técnica é usada na numeração sequencial de notas, em uma linha de controle dedicada
(`SequenciaNotaFiscal`).

## Consequências

**Positivas**

- O saldo **nunca fica negativo**, e nenhuma das operações é perdida em silêncio: uma
  conclui, a outra recebe `SALDO_INSUFICIENTE` informando o saldo real disponível.
- Otimista é o modelo certo aqui: a disputa pelo mesmo produto é rara, então pagar o custo
  de um bloqueio em toda baixa seria caro para proteger o caso incomum.
- A numeração de notas sai sequencial e **sem buraco** mesmo sob criação paralela.
- Verificável: um teste dispara 5 baixas simultâneas sobre um saldo 3 e verifica que
  exatamente 3 passam
  (`backend/tests/Estoque.Api.Tests/BaixaEstoqueTests.cs`).

**Custos aceitos**

- Sob contenção alta, o retry gasta trabalho: uma disputa muito frequente pelo mesmo produto
  faria várias releituras. Em faturamento isso é improvável.
- Limite de 5 tentativas: estourado, a resposta é `CONFLITO_CONCORRENCIA` pedindo nova
  tentativa. É preferível a um laço sem fim.
- O campo `Versao` precisa ser incrementado explicitamente em toda alteração de saldo —
  esquecer disso desativaria a proteção silenciosamente. Coberto por teste.

## Alternativas consideradas

| Alternativa | Por que foi descartada |
|---|---|
| **Bloqueio pessimista (`SELECT ... FOR UPDATE`)** | Não existe em SQLite, e serializaria todas as baixas para proteger um caso raro. |
| **`lock` em memória no serviço** | Só funciona com uma instância. Duas instâncias do Estoque e a proteção evapora — e a promessa de escalar horizontalmente é justamente o motivo de haver microsserviços. |
| **`UPDATE ... SET saldo = saldo - ? WHERE saldo >= ?` (atômico em SQL)** | Correto e eficiente, e foi a alternativa mais séria. Descartado porque tornaria difícil devolver o **saldo anterior e o posterior** de cada item (que a tela mostra e o razão grava) e porque espalharia SQL manual num acesso a dados que é todo EF Core. |
| **Transação com isolamento serializável** | O SQLite já serializa escritas no arquivo; não resolveria o *lost update* entre duas leituras separadas sem bloqueio explícito. |
