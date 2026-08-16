# Changelog

Todas as mudanças relevantes do projeto. O formato segue [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/)
e o versionamento segue [Semantic Versioning](https://semver.org/lang/pt-BR/).

## [1.0.0] — 2026-08-13

Primeira versão completa do sistema de emissão de notas fiscais.

### Adicionado

**Microsserviço de Estoque (porta 5101)**

- Cadastro de produtos com código único, descrição e saldo, com busca, paginação e validação.
- Consulta de produtos em lote (`GET /api/produtos/lote`), evitando N+1 na validação dos
  itens de uma nota.
- Baixa de estoque atômica (`POST /api/estoque/baixas`): ou todos os itens são baixados,
  ou nenhum é.
- Idempotência obrigatória por header `Idempotency-Key`, com índice único no banco.
  Requisição repetida devolve o movimento original com `reprocessado: true`.
- Concorrência otimista no saldo do produto (token `Versao` + retry sobre o saldo atual).
- Razão de movimentações com saldo anterior e posterior de cada item.
- Simulação de falha do serviço (`/api/diagnostico/falha-simulada`) nos modos erro
  imediato (503) e lentidão, sem derrubar o processo.
- Health check e Swagger UI.

**Microsserviço de Faturamento (porta 5102)**

- Cadastro de notas fiscais com numeração sequencial controlada por linha dedicada com
  token de concorrência.
- Status `Aberta` e `Fechada`; notas fechadas são imutáveis.
- Múltiplos produtos por nota, com soma automática de linhas repetidas do mesmo produto.
- Impressão da nota (`POST /api/notas/{id}/imprimir`): baixa o estoque e, só então, fecha
  o documento.
- Chave de idempotência fixa por nota, garantindo que nenhuma tentativa de impressão baixe
  o estoque duas vezes.
- Cliente HTTP tipado do Estoque com política de resiliência (timeout total, retry com
  backoff exponencial e jitter, circuit breaker e timeout por tentativa).
- Distinção entre indisponibilidade do Estoque (503, vale tentar de novo) e recusa de
  negócio do Estoque (repassa status e código originais).
- Health check com verificação da dependência e Swagger UI.

**Front-end (Angular 21 + Angular Material)**

- Tela de produtos: listagem com busca reativa, paginação, cadastro, edição e exclusão.
- Tela de notas fiscais: listagem com filtro por status, busca, impressão direta da linha
  e exclusão.
- Formulário de nota: seleção de produtos com saldo visível, múltiplos itens, aviso quando
  a quantidade excede o saldo.
- Detalhe da nota: impressão com indicador de processamento, exibição dos saldos antes e
  depois, e documento para impressão física ou PDF (`@media print`).
- Tela de diagnóstico: saúde dos dois serviços, controle da falha simulada e execução
  automatizada do cenário de concorrência.
- Aviso global quando algum microsserviço está fora do ar, com verificação a cada 15s.
- Interceptor de erros normalizando qualquer falha HTTP em mensagem exibível.
- Estados de carregando, vazio, erro e sucesso em todas as listagens.

**Persistência**

- SQLite com Entity Framework Core, um banco por microsserviço, com migrations aplicadas
  no start e modo WAL habilitado.
- Carga inicial de 5 produtos de exemplo no primeiro start do Estoque.

**Testes**

- 17 testes de integração no Estoque (CRUD, validações, idempotência, atomicidade,
  concorrência e falha simulada).
- 14 testes de integração no Faturamento (numeração, impressão, resiliência com
  verificação de retry, idempotência e imutabilidade da nota fechada).
- 7 testes no front-end (casca da aplicação e normalização de erros HTTP).

**Infraestrutura**

- Scripts `iniciar-tudo.ps1` e `parar-tudo.ps1`.

**Documentação**

Estruturada segundo quatro padrões consolidados — [Diátaxis](https://diataxis.fr/) para a
taxonomia, [C4](https://c4model.com/) para os diagramas, [ADR](https://adr.github.io/) para
as decisões e docs-as-code para o formato. O raciocínio da escolha está em
`docs/README.md`.

- `README.md` como porta de entrada: pitch, como rodar, índice da documentação e resposta
  de uma linha para cada item do enunciado.
- `docs/detalhamento-tecnico.md` — os 8 itens de detalhamento técnico pedidos, cada um com
  resposta curta para o vídeo, evidência no código e detalhe.
- `docs/arquitetura.md` — diagramas C4 (níveis 1 e 2) e os quatro fluxos críticos em
  diagramas de sequência: impressão, falha do Estoque, concorrência e idempotência.
- `docs/rastreabilidade.md` — matriz requisito do enunciado → implementação → como
  verificar, incluindo o mapa de qual teste cobre qual requisito.
- `docs/roteiro-demonstracao.md` — roteiro do vídeo com o que fazer, o que deve acontecer e
  o que dizer em cada parte.
- `docs/decisoes/` — 8 ADRs no formato MADR simplificado, cada um com contexto, decisão,
  consequências e alternativas descartadas.
- Todos os diagramas em Mermaid, renderizados nativamente pelo GitHub e validados com o
  parser oficial.

### Corrigido

Defeitos encontrados pelos testes automatizados durante o desenvolvimento:

- **Código de erro sobrescrito no ProblemDetails.** No erro de código duplicado, o detalhe
  `codigo` (código do produto) sobrescrevia o `codigo` do erro, e o cliente recebia
  `T-DUPLICADO` em vez de `CODIGO_DUPLICADO`. O código do erro passou a ser gravado por
  último no handler global dos dois serviços, e o detalhe foi renomeado para
  `codigoProduto`.
- **Edição de nota fiscal quebrada (HTTP 500).** Como `ItemNotaFiscal.Id` já vem preenchido
  pelo inicializador da entidade, o EF Core tratava os itens novos como registros
  existentes e emitia `UPDATE` em vez de `INSERT`, resultando em
  `DbUpdateConcurrencyException` em toda edição. A inserção passou a ser marcada
  explicitamente.

### Notas

- O requisito opcional de Inteligência Artificial não foi implementado: dependeria de uma
  chave de API externa que não pôde ser exercitada de ponta a ponta durante o
  desenvolvimento. Os outros dois opcionais (concorrência e idempotência) foram
  implementados e estão cobertos por testes.
- O endpoint de impressão tem um atraso configurável (`Impressao:AtrasoSimuladoMs`, padrão
  1200ms) apenas para tornar o indicador de processamento visível na demonstração.
