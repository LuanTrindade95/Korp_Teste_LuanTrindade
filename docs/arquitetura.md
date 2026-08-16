# Arquitetura

Documento de **explicação**: como as peças se encaixam e por quê. Para as respostas
pontuais do enunciado, ver [detalhamento técnico](detalhamento-tecnico.md); para o
raciocínio por trás de cada escolha, ver [decisões](decisoes/).

Os diagramas seguem o [C4 Model](https://c4model.com/), níveis 1 e 2, e estão escritos em
Mermaid — o GitHub os renderiza direto no navegador.

---

## Nível 1 — Contexto

Quem usa o sistema e o que ele faz. Não há integrações externas: o sistema é autocontido.

```mermaid
flowchart TB
    operador["<b>Operador de faturamento</b><br/><i>[Pessoa]</i><br/><br/>Cadastra produtos, emite<br/>e imprime notas fiscais"]
    sistema["<b>Sistema de Emissão de Notas Fiscais</b><br/><i>[Sistema de software]</i><br/><br/>Controla o catálogo e o saldo de produtos<br/>e emite notas fiscais, baixando o estoque<br/>no momento da impressão"]

    operador -->|"usa pelo navegador<br/>[HTTPS]"| sistema

    style operador fill:#08427b,stroke:#052e56,color:#fff
    style sistema fill:#1168bd,stroke:#0b4884,color:#fff
```

---

## Nível 2 — Contêineres

As unidades que rodam de forma independente. Cada microsserviço tem o seu processo, sua
porta e **seu próprio banco**.

```mermaid
flowchart TB
    operador(["<b>Operador de faturamento</b><br/><i>[Pessoa]</i>"])

    subgraph sistema["Sistema de Emissão de Notas Fiscais"]
        spa["<b>Aplicação Web</b><br/><i>[Angular 21 + Angular Material]</i><br/>porta 4200<br/><br/>Produtos, Notas Fiscais<br/>e Diagnóstico"]

        estoque["<b>Estoque.Api</b><br/><i>[ASP.NET Core 9]</i><br/>porta 5101<br/><br/>Catálogo, saldos, razão de<br/>movimentações e falha simulada"]

        faturamento["<b>Faturamento.Api</b><br/><i>[ASP.NET Core 9]</i><br/>porta 5102<br/><br/>Notas fiscais, numeração<br/>sequencial e impressão"]

        dbEstoque[("<b>estoque.db</b><br/><i>[SQLite]</i><br/><br/>Produtos e movimentos")]

        dbFaturamento[("<b>faturamento.db</b><br/><i>[SQLite]</i><br/><br/>Notas, itens e sequência")]
    end

    operador -->|"[HTTPS]"| spa
    spa -->|"produtos, saldos,<br/>falha simulada<br/>[JSON/HTTP]"| estoque
    spa -->|"notas e impressão<br/>[JSON/HTTP]"| faturamento
    faturamento -->|"<b>baixa de saldo</b><br/>Idempotency-Key + Polly<br/>[JSON/HTTP]"| estoque
    estoque -->|"[EF Core]"| dbEstoque
    faturamento -->|"[EF Core]"| dbFaturamento

    style operador fill:#08427b,stroke:#052e56,color:#fff
    style spa fill:#438dd5,stroke:#2e6295,color:#fff
    style estoque fill:#438dd5,stroke:#2e6295,color:#fff
    style faturamento fill:#438dd5,stroke:#2e6295,color:#fff
    style dbEstoque fill:#438dd5,stroke:#2e6295,color:#fff
    style dbFaturamento fill:#438dd5,stroke:#2e6295,color:#fff
```

### Três propriedades que essa divisão garante

**1. A separação é real, não cosmética.** O Faturamento não tem string de conexão para o
banco do Estoque, nem referência de projeto para ele. Para saber se um produto existe ou
para baixar saldo, só existe um caminho: uma chamada HTTP. Não há projeto compartilhado —
ver [ADR 0003](decisoes/0003-banco-por-servico-sem-projeto-compartilhado.md).

**2. A nota sobrevive ao catálogo.** Cada item de nota guarda uma **cópia** do código e da
descrição do produto no momento em que entrou na nota
(`backend/src/Faturamento.Api/Domain/ItemNotaFiscal.cs`). Uma nota impressa continua legível
mesmo se o produto for renomeado ou excluído depois — e sua leitura não depende do Estoque
estar no ar.

**3. O front-end fala com os dois serviços diretamente.** Não há API Gateway. Para duas APIs
e uma SPA, um gateway seria uma terceira coisa para subir, configurar e manter, resolvendo
um problema que ainda não existe. O CORS de cada serviço libera a origem do front
(`Cors:Origens` no `appsettings.json`).

---

## Fluxo 1 — Impressão bem-sucedida

O ponto onde os dois serviços se encontram. A ordem das operações é deliberada.

```mermaid
sequenceDiagram
    autonumber
    actor U as Operador
    participant S as Aplicação Web
    participant F as Faturamento.Api
    participant E as Estoque.Api
    participant DF as faturamento.db

    U->>S: clica em "Imprimir nota fiscal"
    S->>F: POST /api/notas/{id}/imprimir
    Note over F: valida: a nota existe?<br/>está Aberta? tem itens?
    F->>E: POST /api/estoque/baixas<br/>Idempotency-Key: chave fixa da nota
    Note over E: transação:<br/>valida saldo de todos os itens<br/>aplica a baixa<br/>grava o movimento
    E-->>F: 200 — movimento com saldo antes/depois
    F->>DF: status = Fechada, impressaEm = agora
    F-->>S: 200 — nota + movimento
    S-->>U: nota Fechada e saldos 10 → 8
```

**Por que o estoque é baixado antes de a nota ser fechada.** Se a baixa falhar, não existe
nota fechada sem baixa correspondente. E se a baixa der certo mas a gravação local falhar
(o processo cai entre os passos 6 e 7), a próxima tentativa reenvia a **mesma** chave de
idempotência: o Estoque devolve o movimento já aplicado sem debitar de novo, e a nota é
finalmente fechada. Em nenhum caminho o saldo é debitado duas vezes ou uma nota fecha sem
baixa.

Implementação: `backend/src/Faturamento.Api/Application/ImpressaoService.cs`.

---

## Fluxo 2 — Estoque fora do ar

O que acontece quando a dependência cai. Este é o cenário que a tela de Diagnóstico
provoca sob demanda.

```mermaid
sequenceDiagram
    autonumber
    participant S as Aplicação Web
    participant F as Faturamento.Api
    participant P as Polly
    participant E as Estoque.Api

    S->>F: POST /api/notas/{id}/imprimir
    F->>P: baixar estoque
    P->>E: tentativa 1
    E-->>P: 503
    P->>E: tentativa 2 (após ~300ms)
    E-->>P: 503
    P->>E: tentativa 3 (após ~600ms)
    E-->>P: 503
    P->>E: tentativa 4 (após ~1,2s)
    E-->>P: 503
    Note over P: falhas suficientes:<br/>circuito abre por 5s
    P-->>F: EstoqueIndisponivelException
    F-->>S: 503 ESTOQUE_INDISPONIVEL<br/><b>a nota permanece Aberta</b>
    S-->>S: mensagem: "nada foi alterado,<br/>tente novamente em instantes"
```

**Três comportamentos deliberados aqui:**

- **O retry não cobre 4xx.** "Saldo insuficiente" é resposta final; repetir só geraria carga
  inútil. Só 5xx, 408, timeout e falha de rede são repetidos —
  [ADR 0006](decisoes/0006-politica-de-resiliencia.md).
- **O circuito abre.** Depois de várias falhas, o Polly para de chamar o Estoque por 5
  segundos, em vez de continuar batendo em uma porta que já se sabe fechada. É por isso que,
  ao desligar a falha simulada e tentar imprimir **imediatamente**, a resposta ainda pode
  falar em circuito aberto — comportamento correto, não defeito.
- **Nada é alterado.** A nota continua Aberta, o saldo intacto. Recuperar é só tentar de
  novo.

---

## Fluxo 3 — Concorrência: duas notas disputando a última unidade

Cenário do enunciado: produto com saldo 1 usado simultaneamente por duas notas.

```mermaid
sequenceDiagram
    autonumber
    participant A as Impressão A
    participant B as Impressão B
    participant E as Estoque.Api
    participant DB as estoque.db

    Note over DB: produto P-005 · saldo 1 · versão 0

    par as duas chegam juntas
        A->>E: baixar 1 unidade
    and
        B->>E: baixar 1 unidade
    end

    E->>DB: UPDATE ... SET Saldo=0, Versao=1<br/>WHERE Id=? AND Versao=0
    DB-->>E: 1 linha afetada — A venceu
    E-->>A: 200 — saldo 1 → 0

    E->>DB: UPDATE ... SET Saldo=0, Versao=1<br/>WHERE Id=? AND Versao=0
    DB-->>E: <b>0 linhas afetadas</b><br/>DbUpdateConcurrencyException
    Note over E: descarta o estado em memória<br/>e refaz sobre o saldo atual
    E->>DB: SELECT saldo atual
    DB-->>E: saldo = 0
    E-->>B: 409 SALDO_INSUFICIENTE<br/>(disponível 0, solicitado 1)
```

O `WHERE ... AND Versao=0` é o coração do mecanismo: se outra transação já alterou a linha,
a versão mudou, nenhuma linha é afetada e o EF Core lança
`DbUpdateConcurrencyException`. A operação então é **refeita sobre o saldo novo** — até 5
tentativas — em vez de sobrescrever cegamente o resultado da outra.

**O saldo nunca fica negativo, e nenhuma das duas operações é perdida em silêncio:** uma
conclui, a outra recebe uma recusa explicando o motivo.

Implementação: `backend/src/Estoque.Api/Application/MovimentacaoEstoqueService.cs` e
`Domain/Produto.cs` (campo `Versao`). Decisão:
[ADR 0005](decisoes/0005-concorrencia-otimista-com-token-de-versao.md).

---

## Fluxo 4 — Idempotência: a mesma baixa chegando duas vezes

```mermaid
sequenceDiagram
    autonumber
    participant F as Faturamento.Api
    participant E as Estoque.Api
    participant DB as estoque.db

    F->>E: POST /api/estoque/baixas<br/>Idempotency-Key: K
    E->>DB: SELECT movimento WHERE chave = K
    DB-->>E: não encontrado
    E->>DB: transação: baixa saldos<br/>+ INSERT movimento (chave K)
    DB-->>E: gravado
    E-->>F: 200 — reprocessado=false, saldo 25 → 22

    Note over F,E: retry do Polly, duplo clique<br/>ou reprocessamento após queda

    F->>E: POST /api/estoque/baixas<br/>Idempotency-Key: K <b>(a mesma)</b>
    E->>DB: SELECT movimento WHERE chave = K
    DB-->>E: encontrado
    E-->>F: 200 — <b>reprocessado=true</b>, saldo 25 → 22<br/>(não debitou de novo)
```

A chave de idempotência de uma nota é **gerada uma única vez, na criação da nota**
(`ChaveIdempotenciaImpressao` em `backend/src/Faturamento.Api/Domain/NotaFiscal.cs`), e
nunca muda. Toda tentativa de impressão daquela nota carrega a mesma chave.

A garantia é do **banco**, não da aplicação: a coluna tem índice único
(`backend/src/Estoque.Api/Data/EstoqueDbContext.cs`). Se duas requisições com a mesma chave
chegarem ao mesmo tempo, uma grava e a outra bate no índice — o serviço trata a violação
como repetição e devolve o mesmo movimento.

**Idempotência e retry só funcionam juntos:** sem ela, o retry do Polly seria capaz de
baixar o estoque duas vezes pela mesma nota. Decisão:
[ADR 0004](decisoes/0004-idempotencia-obrigatoria-na-baixa.md).

---

## Modelo de dados

```mermaid
erDiagram
    PRODUTO ||--o{ MOVIMENTO_ITEM : "é movimentado em"
    MOVIMENTO ||--|{ MOVIMENTO_ITEM : contém
    NOTA_FISCAL ||--|{ ITEM_NOTA : contém

    PRODUTO {
        guid Id PK
        string Codigo UK "único"
        string Descricao
        int Saldo
        int Versao "token de concorrência"
    }
    MOVIMENTO {
        guid Id PK
        string ChaveIdempotencia UK "índice único"
        string Origem
        string ReferenciaExterna "id da nota"
        string Tipo
    }
    MOVIMENTO_ITEM {
        guid Id PK
        guid ProdutoId FK
        int Quantidade
        int SaldoAnterior
        int SaldoAtual
    }
    NOTA_FISCAL {
        guid Id PK
        int Numero UK "sequencial"
        string Status "Aberta ou Fechada"
        string Cliente
        guid ChaveIdempotenciaImpressao "fixa por nota"
        int Versao "token de concorrência"
    }
    ITEM_NOTA {
        guid Id PK
        guid ProdutoId "id no Estoque, sem FK"
        string ProdutoCodigo "cópia"
        string ProdutoDescricao "cópia"
        int Quantidade
    }
```

As duas primeiras entidades vivem no banco do **Estoque**; as duas últimas, no do
**Faturamento**. `ITEM_NOTA.ProdutoId` referencia um produto do outro serviço e por isso
**não** é uma chave estrangeira — é um identificador solto, acompanhado da cópia do código e
da descrição.

`SEQUENCIA_NOTA_FISCAL` (uma linha, com `ProximoNumero` e `Versao`) não aparece no diagrama
por não ter relacionamento: é o contador que garante numeração sequencial sem buraco mesmo
sob criação paralela.

---

## Decisões relacionadas

| Assunto | ADR |
|---|---|
| Back-end em C#/.NET em vez de Go | [0001](decisoes/0001-backend-em-csharp.md) |
| SQLite como banco | [0002](decisoes/0002-sqlite-como-banco.md) |
| Um banco por serviço, sem projeto compartilhado | [0003](decisoes/0003-banco-por-servico-sem-projeto-compartilhado.md) |
| Idempotência obrigatória na baixa | [0004](decisoes/0004-idempotencia-obrigatoria-na-baixa.md) |
| Concorrência otimista com token de versão | [0005](decisoes/0005-concorrencia-otimista-com-token-de-versao.md) |
| Política de resiliência e por que 4xx não é repetido | [0006](decisoes/0006-politica-de-resiliencia.md) |
| Botão de imprimir habilitado com o Estoque fora do ar | [0007](decisoes/0007-botao-imprimir-sempre-habilitado.md) |
| Não implementar o requisito opcional de IA | [0008](decisoes/0008-nao-implementar-ia.md) |
