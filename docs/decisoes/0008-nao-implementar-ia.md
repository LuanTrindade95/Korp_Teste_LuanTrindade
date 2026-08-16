# ADR 0008 — Não implementar o requisito opcional de IA

- **Status:** Aceita
- **Data:** 2026-08-13

## Contexto

O enunciado lista três requisitos **opcionais**, "a critério do candidato": (a) tratamento
de concorrência, (b) uso de Inteligência Artificial e (c) idempotência.

Os itens (a) e (c) foram implementados e estão cobertos por testes automatizados.

Para o item (b), as funcionalidades plausíveis — análise da nota, sugestão de descrição de
produto, busca em linguagem natural — têm uma característica em comum: dependem de uma
**chave de API de um provedor externo**. Sem chave, o caminho não roda; e sem rodar, não há
como verificar que funciona.

O projeto tem uma regra que foi seguida em tudo o mais: **nada é declarado pronto sem ter
sido executado de ponta a ponta.** Toda funcionalidade entregue foi verificada em execução
real, e os fluxos críticos têm teste automatizado.

## Decisão

O requisito opcional (b) **não é implementado**, e a ausência é declarada explicitamente no
README, no CHANGELOG e aqui — em vez de silenciosamente omitida.

## Consequências

**Positivas**

- Nada no repositório é código não verificado.
- Não existe um botão que possa falhar durante a demonstração por falta de configuração.
- O esforço foi concentrado nos dois opcionais que podiam ser provados: concorrência e
  idempotência, ambos com teste automatizado **e** demonstração ao vivo pela tela de
  Diagnóstico.

**Custos aceitos**

- Um dos três requisitos opcionais fica sem entrega. É o custo direto e conhecido desta
  decisão.
- Se o avaliador considerar a IA um diferencial importante, a ausência pesa — mitigado
  parcialmente por deixar registrado que foi escolha, e qual foi o critério.

## Alternativas consideradas

| Alternativa | Por que foi descartada |
|---|---|
| **Implementar com integração real, escondendo o botão quando não há chave** | Seria código correto, mas **não verificado em execução** — exatamente o que a regra do projeto proíbe. Entregar um caminho não testado num repositório de avaliação é pior do que não entregá-lo. |
| **"IA" heurística sem modelo** (regras, estatística, ordenação por similaridade) | Chamar heurística de Inteligência Artificial seria desonesto com quem avalia. |
| **Modelo local embarcado** | Peso de download e requisito de hardware desproporcionais a um teste técnico, e transformaria "rodar o projeto" em um problema. |

## Reversão

Esta decisão é fácil de reverter: com uma chave de API disponível, a funcionalidade natural
seria uma **conferência assistida da nota** no serviço de Faturamento — um endpoint que
recebe a nota e os saldos e devolve observações de inconsistência —, exposta na tela de
detalhe e ativada apenas quando a chave estiver configurada.
