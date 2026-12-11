# 2ª fiada com portas e janelas — a defasagem vence o ajuste no batente

Regra do usuário (10/12/2026): a defasagem entre os blocos vence os ajustes nas aberturas; o ajuste vai só até onde não
atrapalha a defasagem. **Não pode haver junta a prumo**, nem na linha do batente (lá uma das fiadas atravessa e o
compatibilizador corta). Peças especiais o mínimo possível. Junta a prumo só se não houver nenhuma outra forma de
resolver a parede — na prática, raríssimo.

## O que estava errado

Caso real: PAR4 (leitura de parede), 520 cm, janelas de 121 cm em 52→173 e 347→468, 1ª lançada com "considerar portas
e janelas" desligado e 2ª com ele ligado. No modelo, a 2ª ficou com 5 juntas a prumo (307,5 · 347,5 · 387,5 · 427,5 ·
467,5). `GeradorDaSegundaDefasada` tirava as peças deslocadas a até um módulo de cada batente que a defasagem quebrava
e refazia a zona pelo gerador das aberturas, que **não conhece as juntas da 1ª**: saía o arranjo padrão que acerta o
batente — o mesmo da 1ª. A regra "junta a prumo" (10000 por junta) só escolhia o lado da defasagem, não chegava nessa zona.

## Como ficou

`EscolhaDaSegundaDefasada.MelhorVariante`: cada trecho, para cada lado, é montado de dois jeitos — acertando os batentes
(como antes) e com a 1ª deslocada atravessando os batentes — e fica o de menor custo total: regras da modulação (peças
especiais, batente fora do lugar) + amarração com a 1ª (junta a prumo 10000, amarração fraca). Assim o acerto do batente
só vence quando não cria junta a prumo nem custa mais em peças.

Teste: `SegundaFiadaComJanelasTests` (a PAR4 com a 1ª do modelo, com e sem a peça 34 em uso). Com a 34 desligada o
código antigo dava juntas a prumo em 107,5 e 147,5; agora nenhuma.

Observação: a 2ª é a 1ª deslocada (D18), então ela repete as peças da 1ª — se a 1ª tem 34 e a 34 foi desligada depois,
a 2ª também terá 34 até a 1ª ser refeita.

## Controle da defasagem (regra do usuário, 11/12/2026 — NÃO codado)
- A 2ª **tem** que respeitar a defasagem com a 1ª. Otimizar as aberturas (acertar batentes) é **sempre tentado**, mas
  só fica se não estragar a defasagem.
- Se a melhor 2ª com aberturas deixar junta a prumo ou amarração fraca, a 2ª pode **ignorar as aberturas** naquele
  trecho (como "considerar portas e janelas" desligado), desde que essa versão defase; o compatibilizador corta na
  janela depois.
- O gerador da 1ª **não** muda (decisão do usuário: "já funciona muito bem").
- Caso que motivou: PAR5 e PAR26 (leituras de 11/12, janela 52–173 em 260 cm, a vizinha passa num nó): a 2ª sobre a 1ª do
  modelo saiu com juntas a 0–10 cm da 1ª. Teste de reprodução: scratchpad `Par5Par26Rascunho.cs`.
- Em aberto: o limite de "respeitar" (só sem a prumo, < 3 cm; sem fraca, < 15 cm; ou meio bloco, 20 cm) e se a troca
  vale por trecho ou pela parede inteira.
- **Resposta do usuário (11/12): a 1ª manda na 2ª.** Se a 1ª não acertou os batentes, a 2ª não precisa se esforçar por
  eles: defasa a 1ª em meio módulo (14x39: 20 cm). O refino nos batentes vai para o compatibilizador no futuro (trocar
  blocos vizinhos dos batentes até a modulação ficar boa). NÃO codado.
