# Documentação

Índice da documentação técnica do projeto. Se você chegou aqui pelo GitHub, o
[README da raiz](../README.md) é a porta de entrada — este diretório é a profundidade.

---

## Por onde começar

| Se você quer... | Leia |
|---|---|
| Rodar o projeto | [README da raiz → Como rodar](../README.md#como-rodar) |
| Conferir se cada item do enunciado foi entregue | [Matriz de rastreabilidade](rastreabilidade.md) |
| As respostas do detalhamento técnico pedido | [Detalhamento técnico](detalhamento-tecnico.md) |
| Entender como as peças se encaixam | [Arquitetura](arquitetura.md) |
| Saber por que cada escolha foi feita | [Decisões (ADRs)](decisoes/) |
| Gravar ou acompanhar a demonstração | [Roteiro de demonstração](roteiro-demonstracao.md) |

---

## O modelo de documentação adotado

A documentação segue quatro padrões consolidados da indústria, cada um resolvendo um
problema diferente. Eles são complementares, não alternativos.

### 1. Diátaxis — a taxonomia

O [Diátaxis](https://diataxis.fr/) (Daniele Procida; adotado por Django, Canonical e
Cloudflare) parte de uma constatação simples: existem **quatro tipos de documentação**, que
servem necessidades diferentes, e misturá-los em um único documento prejudica todos.

| Modo | Serve para | Neste projeto |
|---|---|---|
| **Tutorial** — orientado a aprender | Primeiro contato, passo a passo garantido | [README → Como rodar](../README.md#como-rodar) |
| **How-to** — orientado a um objetivo | Executar uma tarefa específica | [Roteiro de demonstração](roteiro-demonstracao.md) |
| **Reference** — orientado a informação | Consulta pontual, seco e completo | [Detalhamento técnico](detalhamento-tecnico.md) · [Rastreabilidade](rastreabilidade.md) |
| **Explanation** — orientado a entender | O porquê, o contexto, as alternativas | [Arquitetura](arquitetura.md) · [Decisões](decisoes/) |

O erro que isso evita é concreto: uma explicação de *por que* usamos idempotência no meio
do passo a passo de instalação atrapalha quem só quer subir o projeto — e some da vista de
quem queria justamente entender a decisão.

### 2. C4 Model — os diagramas

O [C4](https://c4model.com/) (Simon Brown) organiza diagramas de arquitetura em níveis de
zoom: **Contexto → Contêineres → Componentes → Código**.

Aqui usamos apenas os **níveis 1 e 2**. Com dois microsserviços e uma SPA, descer a nível
de componente produziria diagramas que repetem a estrutura de pastas sem acrescentar
informação — e diagrama que não acrescenta informação só cria mais uma coisa para manter
sincronizada.

### 3. ADR — as decisões

Cada decisão de arquitetura relevante vira um [Architecture Decision
Record](https://adr.github.io/) próprio, no formato [MADR](https://adr.github.io/madr/)
simplificado: **contexto → decisão → consequências → alternativas rejeitadas**.

O que um ADR resolve e um comentário no código não resolve: registrar as alternativas que
foram consideradas e **por que foram descartadas**. Sem isso, seis meses depois alguém
"corrige" a decisão sem saber que ela foi deliberada.

Ver [decisoes/](decisoes/).

### 4. Docs-as-Code — o formato

Toda a documentação é **Markdown versionado junto do código**, no mesmo repositório e no
mesmo commit da mudança que ela descreve. Os diagramas são
[Mermaid](https://mermaid.js.org/), renderizado nativamente pelo GitHub.

A diferença prática em relação a diagramas exportados como imagem: um `.png` sai de sincronia
em silêncio e ninguém percebe. Um diagrama em texto aparece no *diff* do pull request, ao
lado da mudança de código que o tornou obsoleto.

### O que foi deliberadamente deixado de fora

- **[arc42](https://arc42.org/)** — template de 12 seções para documentação de arquitetura.
  Excelente em sistemas grandes; para dois microsserviços seria burocracia: metade das
  seções ficaria vazia ou preenchida por obrigação.
- **C4 níveis 3 e 4** — pelo motivo descrito acima.
- **Documentação gerada de API em Markdown** — as duas APIs já expõem **Swagger UI**
  (`/swagger`), que é executável e nunca sai de sincronia com o código. Duplicar isso em
  Markdown criaria uma segunda fonte de verdade fadada a divergir.

---

## Convenções

- **Toda afirmação técnica aponta para o arquivo onde ela pode ser conferida.** Se um
  documento diz "o retry não cobre 4xx", há um caminho de arquivo ao lado.
- **Português em toda a documentação e no código**, incluindo nomes de classes e variáveis,
  para manter um vocabulário único entre o domínio (nota fiscal, baixa, saldo) e a
  implementação.
- **Um assunto vive em um lugar só.** Quando o README precisa citar algo aprofundado aqui,
  ele resume em uma linha e aponta o link, em vez de repetir o conteúdo.
