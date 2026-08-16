# ADR 0004 — Idempotência obrigatória na baixa de estoque

- **Status:** Aceita
- **Data:** 2026-08-13
- **Relacionada:** [ADR 0006 — Política de resiliência](0006-politica-de-resiliencia.md)

## Contexto

A baixa de estoque é chamada pelo Faturamento por HTTP e **não é naturalmente
idempotente**: aplicá-la duas vezes debita o saldo duas vezes.

Existem pelo menos quatro caminhos pelos quais a mesma baixa pode chegar duas vezes:

1. o **retry do Polly**, quando a primeira tentativa dá timeout mas na verdade foi aplicada;
2. **duplo clique** do usuário no botão de imprimir;
3. **reprocessamento** depois de o Faturamento cair entre a baixa e a gravação da nota;
4. duas requisições **simultâneas** para a mesma nota.

O caso 1 é o mais insidioso: a política de resiliência, criada para tornar o sistema mais
confiável, torna a baixa dupla *mais* provável.

## Decisão

Toda baixa exige o header **`Idempotency-Key`**; sem ele a requisição é recusada com `400`.

A chave tem **índice único** na tabela de movimentos — a garantia é do banco, não da
aplicação. Uma requisição com chave já registrada devolve `200` com o **movimento original**
e `reprocessado: true`, sem tocar no saldo.

Cada nota fiscal recebe uma chave **fixa, gerada uma única vez na criação**
(`ChaveIdempotenciaImpressao`), de modo que todas as tentativas de imprimir aquela nota
carreguem a mesma chave.

## Consequências

**Positivas**

- Retry e idempotência passam a funcionar juntos: repetir a chamada é seguro por
  construção.
- A corrida também está coberta: se duas requisições com a mesma chave chegam ao mesmo
  tempo, uma grava e a outra viola o índice único — o serviço interpreta a violação como
  repetição e devolve o mesmo movimento.
- A tabela de movimentos vira, de graça, um razão auditável: quem baixou, quando, quanto, e
  qual era o saldo antes e depois.
- Torna possível o cenário de recuperação: baixa aplicada + nota não fechada → a próxima
  tentativa fecha a nota sem debitar de novo.

**Custos aceitos**

- O header é **obrigatório**, o que torna a API um pouco menos conveniente de chamar à mão
  (o `.http` de exemplo e o Swagger deixam isso explícito).
- Uma tabela e um índice a mais, e a chave precisa ser guardada na nota.
- A idempotência é **por chave, não por conteúdo**: reusar a mesma chave com um corpo
  diferente devolveria o movimento antigo. Aceitável porque a chave é gerada pelo sistema e
  amarrada a uma nota específica.

## Alternativas consideradas

| Alternativa | Por que foi descartada |
|---|---|
| **Sem idempotência, confiando que o retry só ocorre em falha real** | Falso: um timeout não distingue "não chegou" de "chegou e a resposta se perdeu". Esse é exatamente o caso em que o saldo seria debitado duas vezes. |
| **Deduplicação só em memória** | Perdida a cada restart e não sobrevive a duas instâncias do serviço. |
| **Chave gerada pelo cliente a cada clique** | Cada clique geraria uma chave nova, e duplo clique voltaria a debitar duas vezes. A chave precisa identificar a **operação de negócio** (imprimir esta nota), não a requisição. |
| **Tornar a baixa idempotente pelo id da nota (`ReferenciaExterna`)** | Funcionaria para este caso, mas amarraria o Estoque ao conceito de nota fiscal — um serviço de estoque não deveria saber o que é uma nota. A chave opaca mantém o contrato genérico. |
