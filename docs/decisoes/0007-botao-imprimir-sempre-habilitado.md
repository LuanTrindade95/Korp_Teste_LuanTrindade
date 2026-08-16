# ADR 0007 — Botão de imprimir habilitado mesmo com o Estoque fora do ar

- **Status:** Aceita
- **Data:** 2026-08-13
- **Substitui:** a primeira implementação, em que o botão era desabilitado

## Contexto

A aplicação monitora a saúde dos dois microsserviços a cada 15 segundos e exibe um aviso no
topo quando algum está fora do ar.

A primeira implementação usava esse mesmo estado para **desabilitar o botão de imprimir**
quando o Estoque estava indisponível. Parecia a decisão óbvia de usabilidade: não deixar o
usuário disparar uma ação condenada a falhar.

Ao verificar o comportamento na tela, dois problemas apareceram:

1. **O estado pode estar velho.** A verificação roda a cada 15 segundos. Um serviço que
   voltou há 10 segundos ainda aparece como fora do ar, e o botão bloqueia uma impressão que
   funcionaria perfeitamente.
2. **Escondia o requisito.** Com o botão desabilitado, era impossível provocar e demonstrar
   o tratamento de falha que o enunciado pede — a mensagem de erro, a nota permanecendo
   aberta, a recuperação. O sistema ficava mudo justamente onde deveria falar.

## Decisão

O botão de imprimir **permanece habilitado** mesmo quando a última verificação indicou que
o Estoque está fora do ar.

A tela comunica o risco em vez de bloquear:

- aviso fixo no topo da aplicação enquanto algum serviço estiver indisponível;
- aviso específico ao lado do botão: *"Na última verificação o serviço de Estoque estava
  indisponível. Você pode tentar mesmo assim — nada é alterado se a chamada falhar."*;
- se falhar, um painel de erro explica o motivo, confirma que **a nota continua Aberta** e
  que nenhum saldo foi alterado.

## Consequências

**Positivas**

- Nenhuma impressão válida é bloqueada por um health check desatualizado.
- O comportamento de resiliência fica demonstrável, que é o que o enunciado pede.
- A informação chega ao usuário de forma honesta: "provavelmente vai falhar, e falhar não
  custa nada" é mais útil do que um botão cinza sem explicação.

**Custos aceitos**

- O usuário pode disparar uma ação que vai falhar. Aceitável porque falhar é **barato e
  seguro**: nada é alterado, a nota continua aberta, e a mensagem diz o que fazer.
- Uma tentativa condenada gasta o ciclo de retry (até alguns segundos) antes de responder.

## Alternativas consideradas

| Alternativa | Por que foi descartada |
|---|---|
| **Manter o botão desabilitado** (implementação original) | Bloqueia impressões válidas por causa de estado velho e esconde o comportamento que o requisito pede para demonstrar. |
| **Verificar a saúde no momento do clique, antes de imprimir** | Uma requisição a mais para evitar outra, com a mesma janela de desatualização entre a verificação e a chamada real. Além disso, o próprio endpoint de impressão já responde a essa pergunta. |
| **Reduzir o intervalo do health check para 2–3s** | Reduz a janela sem eliminá-la, e multiplica requisições de monitoramento em todas as telas para atender um caso de borda. |
