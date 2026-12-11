# Nós gêmeos — spec (regras decididas em 10/12/2026, ainda não implementado)

## O problema (leitura de Elevação 3 - b, 10/12/2026)

Elevação 3 - b (520 cm, Grupo 5) tem nas duas pontas uma parede do **Grupo 4**: a da esquerda e uma cópia espelhada
na direita. As duas cópias são iguais, então amarram igual: **vão na 1ª fiada, passam na 2ª**.

| Fiada | Nó da esquerda (s = 0)                         | Nó da direita (s = 520)                              |
|-------|------------------------------------------------|------------------------------------------------------|
| 1ª    | 3 - b passa (bloco de −8 a 28); Grupo 4 vão ✔  | 3 - b para em 513 e o Grupo 4 deixa vão → **nó vazio** ✘ |
| 2ª    | Grupo 4 passa (54); 3 - b começa em 7 ✔        | Grupo 4 passa (54) e 3 - b vai até 528 → **dois blocos** ✘ |

A parede presa entre duas cópias do mesmo grupo precisa passar **na mesma fiada nas duas pontas**. A modulação dela
alterna (passa na 1ª de um lado e na 2ª do outro), e a Edição de nós só acerta o nó editado: a cópia do grupo leva a
mudança para o outro nó, mas a parede do meio não acompanha.

## Regras (decididas com o usuário)

- **Nós gêmeos:** nós que a replicação de um grupo torna iguais — o nó de uma parede do grupo e o nó correspondente
  em cada cópia dela (pela transformação do membro, espelhadas incluídas). Todos os gêmeos têm a **mesma amarração**:
  a parede do grupo passa (ou vai) na mesma fiada em todos.
- **Sempre**, não só na edição:
  - **1ª fiada** (todas juntas, pela parede inicial, pela ordem): os gêmeos são decididos juntos; o conflito não chega
    a aparecer.
  - **Edição de nós:** inverter um nó inverte os gêmeos dele; as paredes de todos esses nós são refeitas juntas, num
    Ctrl+Z.
  - **Cadeia do editor:** reprocessar uma parede continua com as vizinhas fixas; como os gêmeos já saem iguais, a cadeia
    não cria o desencontro.
- **Fechamento da parede do meio:** para passar na mesma fiada nas duas pontas ela usa as peças ligadas em "Blocos em
  uso" (34, 54, 19, 4…) e, se ainda faltar, juntas variáveis dentro da faixa (a parede fica vermelha, como hoje).
- Só vale com o agrupador ligado (sem grupos não há gêmeos).

## Implementação proposta

1. **Core — `NosGemeos`:** a partir das famílias (`LeituraDoAgrupador`: referência, membros, transformação) e do grafo de
   nós, monta as classes de gêmeos: para cada nó de uma parede de família, o nó do membro na posição correspondente
   (a mesma conversão de posição da `CadeiaDePropagacao`). Testes no Core.
2. **Planejamento com gêmeos:** planeja como hoje; em cada classe, a decisão do primeiro nó (ou a que já está no modelo,
   se algum gêmeo está fora da seleção) vira decisão fixa dos outros (`decisoesFixas`, as mesmas da Edição de nós), e
   planeja de novo. Sem mexer na busca do planejador.
3. **Edição de nós:** o alvo vira o nó + os gêmeos; `EdicaoDeNo` inverte todos e refaz as paredes deles juntas.
4. **Leitor de parede:** seção `nos`, com os gêmeos de cada nó, para conferir.

## Simetria da parede (decidido em 10/12/2026)

- **Reconhecimento:** a parede é simétrica quando, dobrada no meio do eixo, as aberturas (tipo, início/fim, base/topo)
  e os nós (posição, tipo, espessura e lado de chegada da vizinha) coincidem com folga de **0,1 cm**.
- **Sempre que for simétrica**, com ou sem grupos: o plugin modula metade e espelha a outra, na 1ª e na 2ª fiada.
  Assim a parede amarra igual nas duas pontas — é o fechamento natural da parede presa entre nós gêmeos.
- **Centro:** se a metade não fecha só com as peças, entra uma **peça especial em uso centrada** no eixo de simetria;
  se ainda faltar, juntas variáveis iguais nos dois lados. Nó no centro (como o do Grupo 6 na 3 - b) fica simétrico
  por si: o vão ou o bloco que passa fica centrado.
- Elevação 3 - b confere: janelas 52→173 e 347→468, Grupo 4 e a cópia espelhada nas pontas, Grupo 1 e Grupo 10 a
  d = −20 dos dois lados, Grupo 6 no meio (s = 260). Metades: 1ª 34+39+39+39+34+34+34, 2ª 39+39+39+34+34+34, com
  o 54 centrado na 2ª.
- **Implementação proposta:** Core `SimetriaDaParede` (reconhece e devolve o eixo de simetria; testes) e, no
  planejamento, a parede simétrica vira duas metades com o nó do centro fixo, e a segunda metade é o espelho da
  primeira. O leitor de parede mostra se a parede é simétrica e, se não for, o que quebrou a simetria.

## Correções no OK do editor e na Edição de nós (decidido em 10/12/2026)

O usuário descartou "virar alerta": uma vez desencontrado, a Edição de nós não conserta — fica alternando. Por quê
(lido no código):
- A Edição de nós decide "inverter" lendo quem passa na 1ª fiada; num nó desencontrado (ninguém passa na 1ª, os dois
  passam na 2ª) inverter não tem sentido.
- Ela refaz as paredes do nó com os outros nós "como estão no modelo"; a cópia do grupo editada vira a referência
  ("última vence") e o OK leva a mudança para a outra cópia, que desencontra o outro nó. Conserta um lado, quebra o outro.
- O OK replica e depois refaz as vizinhas, mas um nó por vez, com os outros fixos, e não confere o resultado.

Medidas:
- **Edição de nós com gêmeos:** clicar num nó trata a classe inteira de gêmeos (o nó e os correspondentes nas cópias do
  grupo): uma decisão só, e todas as paredes desses nós refeitas juntas, com a decisão fixa em todos. Como as cópias
  ficam iguais, a replicação do OK não muda nada e não há "última vence".
- **Consertar em vez de inverter:** nó desencontrado (vazio ou com dois blocos) não é invertido: recebe a decisão do
  gêmeo que está certo (ou da referência do grupo). Nó certo continua sendo invertido.
- **OK do editor:** cada parede da cadeia é refeita **uma vez, com todos os nós dela fixos ao mesmo tempo** (os gêmeos
  já decididos), simétrica se for simétrica, com peças especiais e juntas variáveis se precisar. Depois de aplicar, o
  OK confere os nós que mexeu (1ª e 2ª fiada: vazio, sobreposição) e conserta o que sobrou pela regra acima.
- **Cota diferente não existe:** paredes iguais sempre nascem no mesmo nível; mudança de nível é outra parede.
- **Primeiro passo da implementação:** reproduzir a Elevação 3 - b num teste do Core (520 cm, T nas duas pontas com a
  mesma amarração, T no meio) para fixar o comportamento antes de mexer no planejador.
