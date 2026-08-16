# ADR 0003 — Um banco por serviço, sem projeto compartilhado

- **Status:** Aceita
- **Data:** 2026-08-13

## Contexto

O enunciado pede **arquitetura de microsserviços** com no mínimo dois serviços: Estoque e
Faturamento.

O jeito mais rápido de "ter dois microsserviços" é criar dois projetos que compartilham um
terceiro com as entidades e apontam para o mesmo banco. Isso passa na inspeção superficial e
não é uma arquitetura de microsserviços: é um monólito distribuído — com o custo de
distribuição e nenhum dos benefícios, porque os serviços continuam impossíveis de evoluir e
implantar separadamente.

Existe uma tensão real na outra direção: sem projeto compartilhado, algum código
inevitavelmente se parece entre os dois serviços.

## Decisão

Cada microsserviço tem **o seu próprio banco** e **nenhum projeto compartilhado** com o
outro. A única forma de comunicação é HTTP.

Quando um serviço precisa de dado do outro, ou ele **chama a API**, ou ele **guarda uma
cópia** do que precisa no momento em que o dado entrou (*snapshot*).

## Consequências

**Positivas**

- A separação é verificável, não declarada: o Faturamento não tem string de conexão nem
  referência de projeto para o Estoque. Se o Estoque cair, dá para ver exatamente o que
  para de funcionar e o que continua.
- Cada serviço pode mudar o próprio esquema e o próprio contrato de erro sem recompilar o
  outro.
- Uma nota impressa continua legível mesmo se o produto for renomeado ou excluído, porque
  código e descrição foram copiados para dentro do item da nota
  (`backend/src/Faturamento.Api/Domain/ItemNotaFiscal.cs`).

**Custos aceitos**

- **Duplicação deliberada:** `RegraDeNegocioException` e `GlobalExceptionHandler` existem
  nos dois serviços com forma parecida. Extrair para um pacote comum acoplaria os dois no
  mesmo ciclo de release — exatamente o que a decisão evita.
- **Sem integridade referencial entre serviços:** `ItemNotaFiscal.ProdutoId` aponta para uma
  linha de outro banco e não é chave estrangeira. Quem valida a existência do produto é uma
  chamada HTTP na criação da nota.
- **Consistência é eventual por construção:** o saldo que a tela de nota mostra é o do
  momento da consulta; a verdade sobre saldo só existe no instante da baixa, dentro do
  Estoque. É por isso que a validação decisiva acontece lá, e não no Faturamento.

## Alternativas consideradas

| Alternativa | Por que foi descartada |
|---|---|
| **Banco único compartilhado pelos dois serviços** | Monólito distribuído. Uma mudança de esquema quebraria os dois; a independência seria só aparente. |
| **Projeto `Shared`/`Common` com entidades e DTOs** | Acoplaria os dois serviços no mesmo ciclo de build e release, e faria o contrato entre eles ser uma referência de assembly em vez de um contrato HTTP versionável. |
| **`ItemNotaFiscal` guardando só o `ProdutoId`** | A leitura de qualquer nota passaria a depender do Estoque estar no ar, e uma nota antiga mudaria de conteúdo se o produto fosse renomeado. |
