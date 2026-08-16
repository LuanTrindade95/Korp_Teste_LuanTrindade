# ADR 0006 — Política de resiliência e por que 4xx não é repetido

- **Status:** Aceita
- **Data:** 2026-08-13
- **Relacionada:** [ADR 0004 — Idempotência](0004-idempotencia-obrigatoria-na-baixa.md)

## Contexto

O requisito obrigatório 2 do enunciado pede um cenário em que **um dos microsserviços
falha**, e que o sistema seja capaz de **se recuperar** e **dar feedback apropriado** ao
usuário.

A chamada Faturamento → Estoque é o único acoplamento em tempo real do sistema. Ela pode
falhar de formas muito diferentes, e tratar todas igual seria errado:

- o Estoque está fora do ar (conexão recusada);
- está no ar mas lento (timeout);
- respondeu `500` (erro interno dele);
- respondeu `409 SALDO_INSUFICIENTE` (funcionou perfeitamente e recusou).

Os três primeiros são transitórios: repetir pode dar certo. O quarto é uma **decisão de
negócio**: repetir dará exatamente o mesmo resultado.

## Decisão

Política do **Polly v8** aplicada ao `HttpClient` tipado do Estoque, com as estratégias
aninhadas nesta ordem (a primeira registrada é a mais externa):

```
timeout total (20s)
  └── retry (3 tentativas, backoff exponencial com jitter, base 300ms)
        └── circuit breaker (50% de falhas em janela de 30s, mínimo 5 chamadas; pausa 5s)
              └── timeout por tentativa (4s)
```

O `ShouldHandle` padrão do `HttpRetryStrategyOptions` é mantido de propósito: ele cobre
**5xx, 408, timeout e falhas de rede — e não cobre 4xx**.

O cliente HTTP traduz o resultado em duas exceções distintas, que o resto do sistema trata
de formas opostas:

| Situação | Exceção | Resposta ao usuário |
|---|---|---|
| Fora do ar, lento, 5xx, circuito aberto | `EstoqueIndisponivelException` | `503` — "tente novamente em instantes" |
| Respondeu e recusou | `EstoqueRecusouException` | Status e código originais repassados |

Um **health check separado**, sem política de resiliência, alimenta o indicador de saúde da
tela — ele precisa da resposta imediata e não deve alimentar o circuit breaker.

## Consequências

**Positivas**

- Falha transitória é absorvida sem o usuário ver: o retry resolve antes de virar erro.
- Falha persistente para de gastar recursos: o circuito abre e as chamadas são rejeitadas
  na hora, em vez de cada uma esperar o timeout.
- A recuperação é automática: passados os 5 segundos o circuito testa sozinho e volta a
  deixar passar. Não há passo manual de correção.
- A mensagem ao usuário é acionável e distingue os dois casos — "aguarde e tente de novo"
  versus "falta saldo, e este é o saldo disponível".
- Verificável: um teste provoca indisponibilidade e **conta as tentativas** para provar que
  o retry aconteceu (`backend/tests/Faturamento.Api.Tests/ImpressaoTests.cs`).

**Custos aceitos**

- **O circuito aberto aparece na demonstração.** Ao desligar a falha simulada e imprimir
  imediatamente, a resposta ainda pode ser "circuito aberto, aguarde alguns segundos". É o
  comportamento correto, mas exige explicação — documentado no
  [roteiro de demonstração](../roteiro-demonstracao.md).
- Uma falha real pode custar até ~20s ao usuário antes de virar erro, no pior caso da soma
  dos timeouts.
- Retry só é seguro porque a baixa é idempotente ([ADR 0004](0004-idempotencia-obrigatoria-na-baixa.md)).
  As duas decisões não se sustentam separadas.

## Alternativas consideradas

| Alternativa | Por que foi descartada |
|---|---|
| **Sem política nenhuma, deixando o erro subir** | Não atenderia o requisito de recuperação: qualquer soluço de rede viraria erro na cara do usuário. |
| **Só retry, sem circuit breaker** | Com o serviço fora do ar, cada requisição pagaria o ciclo completo de tentativas. Sob carga, isso mantém o serviço caído sob pressão em vez de aliviá-lo. |
| **Repetir também os 4xx** | Repetir `SALDO_INSUFICIENTE` gera carga inútil e atrasa a resposta ao usuário para chegar à mesma conclusão. |
| **Fila e processamento assíncrono da impressão** | Resolveria a indisponibilidade de forma mais robusta, mas mudaria a natureza da funcionalidade: o enunciado descreve um botão com indicador de processamento e resultado imediato, não um trabalho em segundo plano. |
| **Health check com a mesma política de resiliência** | Alimentaria o circuit breaker com chamadas de monitoramento e faria o indicador demorar segundos para atualizar. |
