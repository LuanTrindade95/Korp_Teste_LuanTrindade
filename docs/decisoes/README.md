# Decisões de arquitetura (ADRs)

Cada decisão relevante deste projeto está registrada em um arquivo próprio, no formato
[ADR](https://adr.github.io/) — *Architecture Decision Record* — seguindo o
[MADR](https://adr.github.io/madr/) simplificado.

## Por que registrar decisões

Um comentário no código explica **o que** ele faz. Um ADR registra **o que foi
considerado e descartado**, que é a informação que se perde primeiro e a que mais custa
caro depois: sem ela, alguém "corrige" seis meses depois uma escolha que era deliberada, e
o motivo original só reaparece quando o problema volta.

Em um teste técnico o valor é o mesmo, comprimido: deixa explícito o que foi escolha
consciente e o que seria omissão.

## Formato

Cada ADR tem cinco seções fixas:

| Seção | Responde |
|---|---|
| **Status** | Aceita, substituída ou revertida |
| **Contexto** | Qual era a situação e a restrição real |
| **Decisão** | O que foi decidido, na voz ativa |
| **Consequências** | O que ganhamos e o que aceitamos pagar |
| **Alternativas consideradas** | O que mais estava na mesa e por que caiu |

ADRs são **imutáveis**: uma decisão que muda não é editada, é substituída por um novo ADR
que referencia o anterior.

## Índice

| # | Decisão | Status |
|---|---|---|
| [0001](0001-backend-em-csharp.md) | Back-end em C#/.NET em vez de Go | Aceita |
| [0002](0002-sqlite-como-banco.md) | SQLite como banco de dados | Aceita |
| [0003](0003-banco-por-servico-sem-projeto-compartilhado.md) | Um banco por serviço, sem projeto compartilhado | Aceita |
| [0004](0004-idempotencia-obrigatoria-na-baixa.md) | Idempotência obrigatória na baixa de estoque | Aceita |
| [0005](0005-concorrencia-otimista-com-token-de-versao.md) | Concorrência otimista com token de versão | Aceita |
| [0006](0006-politica-de-resiliencia.md) | Política de resiliência e não repetir 4xx | Aceita |
| [0007](0007-botao-imprimir-sempre-habilitado.md) | Botão de imprimir habilitado mesmo com o Estoque fora do ar | Aceita |
| [0008](0008-nao-implementar-ia.md) | Não implementar o requisito opcional de IA | Aceita |
