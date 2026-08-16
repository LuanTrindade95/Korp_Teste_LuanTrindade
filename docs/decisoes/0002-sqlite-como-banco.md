# ADR 0002 — SQLite como banco de dados

- **Status:** Aceita
- **Data:** 2026-08-13

## Contexto

O enunciado exige **conexão real com banco de dados**, com os cadastros persistidos
fisicamente, e deixa a escolha do banco a critério do candidato.

Há uma restrição prática que pesa: o projeto será avaliado por outra pessoa, em outra
máquina, provavelmente com pouco tempo. Todo passo de instalação entre `git clone` e "está
rodando" é um ponto onde a avaliação pode travar por um motivo que não tem nada a ver com o
código.

## Decisão

**SQLite** com **Entity Framework Core**, um arquivo de banco por microsserviço, criado
automaticamente no start pela aplicação das migrations. O modo **WAL** é ligado na
inicialização.

## Consequências

**Positivas**

- Zero instalação: `git clone` → três comandos → rodando. Sem container, sem servidor de
  banco, sem string de conexão para configurar.
- Persistência física real e verificável: derrubar e subir os serviços mantém produtos,
  notas e movimentos.
- Como todo o acesso passa por EF Core, trocar de provider é mudar o pacote e a string de
  conexão — o código de aplicação não muda.
- O modo WAL faz leituras não bloquearem escritas, o que importa no cenário de concorrência.

**Custos aceitos**

- **O SQLite não tem `rowversion`.** Resolvido com um token de concorrência inteiro
  (`Versao`) — ver [ADR 0005](0005-concorrencia-otimista-com-token-de-versao.md).
- **Escritas são serializadas** no nível do arquivo. Para a escala deste projeto é
  irrelevante; num sistema real de faturamento com carga concorrente, seria o motivo para
  migrar.
- Não exercita recursos que só um banco cliente-servidor tem (níveis de isolamento
  configuráveis, `SELECT ... FOR UPDATE`, pool de conexões remoto).

## Alternativas consideradas

| Alternativa | Por que foi descartada |
|---|---|
| **PostgreSQL via Docker Compose** | Tecnicamente superior e mais próximo de produção, e o `rowversion`/`xmin` resolveria a concorrência nativamente. Descartado pelo custo de avaliação: exige Docker instalado e funcionando, pull de imagem e um passo a mais que pode falhar por rede ou porta ocupada. |
| **SQL Server LocalDB** | Só Windows, e ainda assim exige instalação separada. |
| **Banco em memória (`InMemory` do EF Core)** | Descartado de imediato: o enunciado pede persistência **física**, e o provider em memória nem sequer valida restrições relacionais. |
