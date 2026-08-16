# ADR 0001 — Back-end em C#/.NET em vez de Go

- **Status:** Aceita
- **Data:** 2026-08-13

## Contexto

O enunciado permite escolher entre **Golang e C#** para o back-end, e pede no detalhamento
técnico tanto "gerenciamento de dependências no Golang (*se aplicável*)" quanto "frameworks
utilizados no Golang **ou** C#". As duas linguagens atendem ao requisito.

O problema a resolver tem três exigências técnicas concretas, todas na fronteira entre os
dois microsserviços:

1. controle de concorrência sobre o saldo de um produto disputado por duas notas;
2. política de resiliência na chamada HTTP entre serviços (timeout, retry, circuit breaker);
3. tratamento de erros padronizado, com código estável e mensagem exibível.

## Decisão

O back-end é escrito em **C# com .NET 9**.

## Consequências

**Positivas**

- Concorrência otimista sai pronta do EF Core (`IsConcurrencyToken()`), sem SQL escrito à
  mão para o `WHERE ... AND versao = ?`.
- A política de resiliência é o **Polly v8** integrado ao pipeline do `HttpClient` via
  `Microsoft.Extensions.Http.Resilience` — configuração declarativa, sem laço de retry
  artesanal.
- `IExceptionHandler` + `ProblemDetails` (RFC 7807) dão um contrato de erro padronizado
  sem biblioteca extra.
- `WebApplicationFactory` permite testes que sobem a API inteira em memória, com o pipeline
  HTTP e o banco reais.

**Custos aceitos**

- O item "gerenciamento de dependências no Golang" do detalhamento fica respondido como
  "não se aplica" — previsto pelo próprio enunciado com o "*se aplicável*", mas ainda assim
  uma pergunta que não é respondida com um `go.mod` real. Mitigado documentando o
  equivalente .NET em [detalhamento técnico → item 5](../detalhamento-tecnico.md#5-gerenciamento-de-dependências-no-golang).
- Binário maior e start um pouco mais lento que um equivalente em Go — irrelevante nesta
  escala.

## Alternativas consideradas

| Alternativa | Por que foi descartada |
|---|---|
| **Go** (`net/http` + `chi`, `database/sql`, `sony/gobreaker`) | Atenderia, mas os três pontos centrais do problema — concorrência, resiliência e contrato de erro — precisariam ser construídos à mão. Em especial, Go não tem equivalente direto do Polly: seria retry próprio + `gobreaker` + timeout costurados manualmente, mais código para escrever e testar sem ganho para o requisito. |
| **Go apenas para responder ao item do enunciado** | Escolher linguagem para responder melhor a uma pergunta de documentação, e não pela adequação ao problema, é a decisão errada pelo motivo errado. |
