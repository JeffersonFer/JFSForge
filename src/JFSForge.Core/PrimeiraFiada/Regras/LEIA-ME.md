# Regras da 1ª fiada — como estão organizadas e onde mexer

## O princípio

- **Números ficam no arquivo da linha** (`Linhas/Linha14.cs`, `Linhas/Linha19.cs`). As classes de regra não guardam
  nenhum número de calibração — só a lógica de "onde a peça está".
- **O que é de uma peça** (custo por lugar, onde é proibida, cuidados) fica na **tabela de peças** da linha.
  **O que não depende da peça** (por peça usada, por cm de folga, amarração) fica nos **pesos** da linha.
- **Papéis** (`PapelPeca`: Inteiro, Canto, Meio, T, Compensador) dizem *o que a peça é*; a tabela diz *quanto custa*.
- O gerador de candidatos e a geometria (grafo, trechos) não têm preferência nenhuma: só montam as opções.

## O arquivo da linha (ex.: `Linhas/Linha14.cs`)

Três seções, nesta ordem:

1. **PEÇAS** — `CustoDasPecas`: uma entrada por peça, com nome em cada valor:

   | Campo | O que é |
   |---|---|
   | `NoTrecho` | custo em posição comum |
   | `NaQuina` | custo como peça da quina do L (`null` = proibida) |
   | `NaPontaLivre` | custo na ponta livre/fim de parede (`null` = proibida) |
   | `NoBatente` | custo inteira faceando o batente de porta/janela, por fora: termina no batente e o bloco de dentro começa a 1 cm (`null` = proibida: paga `PecaRuimNoBatente`, `JuntaAlteradaLongeDoBatente`, com aviso; não elimina). Linha 14: 39 e 34; 54 raro; 19, 4 e 9 nunca |
   | `SobraNoBatente` | custo como a peça que o compatibilizador deixa ao recortar um bloco que atravessa o batente (encostada no batente, diferença na junta de fora: ideal 0,5–2 cm; aceita paga `JuntaForaDaFaixaIdeal`). Linha 14: 19, 34, 39 |
   | `NoVao` | custo inteira dentro de um vão que puxa compensadores (no lugar de `NoTrecho`; menor, nunca zero) |
   | `ForaDoMeioDaParede` | custo extra fora do meio do trecho (empurra para o meio) |
   | `AoLadoDo54` | custo extra por 54 encostado em linha |
   | `EncostadaNaQuina` | custo extra encostada numa quina de L |
   | `PodeEncostarNo54Perpendicular` | `false` = nunca na ponta que para no 54 do T/cruz |
   | `PodeFicarNaAmarracaoDoL` | `true` = não paga `ForaDoMeioDaParede` na amarração do L |
   | `AvisarNoTrecho` | avisa o usuário quando usada fora da ponta livre |
   | `MaximoPorTrecho` | quantas o gerador pode usar num trecho |

2. **PESOS** — `Pesos`: `PorPecaUsada`, `PorCentimetroDeFolga`, `PecaRuimNoBatente`, `JuntaAPrumo` (+ `JuntaAPrumoAteCm`),
   `AmarracaoFraca` (+ `AmarracaoFracaAteCm`), `AmarracaoMenorQueMeioBloco`.

3. **LIMITES** — `Limites`: `EspeciaisPorTrecho` (sem contar as peças da quina), `EspeciaisNoMeio` e
   `DefasagemDaSegundaFiadaCm` (a 2ª fiada é a 1ª deslocada esta medida, D18).
   Limite baixo demais pode deixar de fora a única solução de um trecho; alto demais deixa o cálculo lento.

Escala de referência: 0 = desejado · 10–30 = aceitável · 50–100 = evitar · 200–300 = quase nunca · 10000 = junta a prumo.
Trecho que não fecha de jeito nenhum custa 1.000.000 (`ModuladorDeLinha.CustoDeSegmentoSemModulacao`).

## Mudanças mais comuns

| Quero… | Onde |
|---|---|
| Uma peça mais cara ou mais barata | `Linha14.cs` → PEÇAS → `NoTrecho` / `NaQuina` / `NaPontaLivre` |
| Proibir uma peça na quina ou na ponta livre | `Linha14.cs` → PEÇAS → o campo com `null` |
| Empurrar (ou não) uma peça para o meio da parede | `Linha14.cs` → PEÇAS → `ForaDoMeioDaParede` |
| Evitar uma peça ao lado do 54 | `Linha14.cs` → PEÇAS → `AoLadoDo54` |
| Evitar uma peça encostada na quina do L | `Linha14.cs` → PEÇAS → `EncostadaNaQuina` |
| Proibir uma peça perpendicular ao 54 do T/cruz | `Linha14.cs` → PEÇAS → `PodeEncostarNo54Perpendicular = false` |
| Avisar quando uma peça for usada | `Linha14.cs` → PEÇAS → `AvisarNoTrecho = true` |
| Mudar a amarração entre a 1ª e a 2ª fiada | `Linha14.cs` → PESOS |
| Mudar o custo das juntas variáveis (fora do módulo) | `Linha14.cs` → PESOS (`PorCentimetroDeJuntaVariavel`, `JuntaForaDaFaixaIdeal`) |
| Mudar a faixa ideal das juntas (0,5–2 cm) ou o comportamento fora do módulo | configuração `ForaDoModulo` (`ConfiguracaoPrimeiraFiada.cs`) |
| Mudar a altura da fiada (20 cm: bloco + junta) | configuração `AlturaDaFiadaCm` (`ConfiguracaoPrimeiraFiada.cs`) — única fonte no plugin |
| Mudar como as juntas das duas fiadas são escolhidas juntas | `Modulacao/EscolhaConjuntaDeCandidatos.cs` (usada pela previsão e pelo gerador da 2ª) |
| Testar mais (ou menos) combinações | `Linha14.cs` → LIMITES (e PEÇAS → `MaximoPorTrecho`) |
| Ligar/desligar uma regra | `Regras/RegistroDeRegras.cs` (uma linha por regra) |
| Mudar quem passa no L (convenção) | `Regras/QuemPassa/DecisaoDeQuemPassa.cs` + configuração `RegrasDeQuemPassa` |
| Mudar como T e cruz são decididos | `Regras/QuemPassa/DecisaoDeQuemPassa.cs` → `DecidePeloEncaixe` |
| Mudar o que é "quina", "meio", "ao lado do 54" | `Regras/PosicaoNoTrecho.cs` (vale para todas as regras) |
| Mudar o que pode ficar no batente de porta/janela | `Linha14.cs` → PEÇAS → `NoBatente` (e PESOS → `PecaRuimNoBatente`) |
| Puxar mais (ou menos) compensadores para dentro dos vãos | `Linha14.cs` → PEÇAS → `NoVao`; janelas: configuração `Aberturas.CompensadoresSobJanelas` |
| Mudar o que é "faceando", "atravessando", "perto do nó" num batente | `Aberturas/MedicaoDeBatentes.cs` (geometria) e `Regras/Preferencias/PecaNoBatente.cs` → `AvaliarBatente` (julgamento) |
| Mudar como o gerador acerta os batentes (peças testadas na âncora, feixe) | `Modulacao/GeradorComVaos.cs` |
| Mudar a defasagem da 2ª fiada (meio bloco) | `Linha14.cs` → LIMITES → `DefasagemDaSegundaFiadaCm` (e configuração por linha) |
| Mudar como a 2ª fiada é tirada da 1ª (pontas, batentes, lado) | `Modulacao/SegundaFiadaDefasada.cs` (D18) |

## Pastas e arquivos

```
Regras/
  RegistroDeRegras.cs       lista de todas as regras de modulação (uma linha por regra, com comentário)
  PosicaoNoTrecho.cs        "onde a peça está" — usado por todas as regras
  Restricoes/               eliminam o candidato
    PecaPermitidaNoLugar.cs       quina e ponta livre (tabela: null = proibida)
    NuncaEncostadaNo54.cs         9 nunca perpendicular ao 54 do T/cruz
    CompensadoresNuncaVizinhos.cs 4 e 9 nunca lado a lado (também nas aberturas, D24)
    MedidasDoTrecho.cs            folga só na ponta livre; não passar do comprimento
  Preferencias/             somam custo; vence o menor
    CustoDasPecasNoTrecho.cs      custo de cada peça pelo lugar (a regra principal)
    PecaForaDoMeioDaParede.cs     empurra 4 e 9 para o meio
    PecaAoLadoDo54.cs             evita 4 e 9 encostados no 54
    PecaEncostadaNaQuina.cs       9 na quina do L: raríssimo
    PecaNoBatente.cs              batente de porta/janela: por fora 39, 34 ou 19 (sobra do recorte também) — D17
    AjusteNaJuntaDoBatente.cs     em trecho com vão, o ajuste de junta fica ao lado da peça do batente — D17
    MenosPecasEFolga.cs           por peça usada; folga na ponta livre; juntas variáveis (fora do módulo)
  Amarracao/                entre a 1ª fiada e a 2ª prevista
    RegrasDeJuntas.cs             junta a prumo, amarração fraca, menor que meio bloco
  QuemPassa/                quem passa em cada encontro na 1ª fiada (a 2ª é sempre o inverso)
```

## Como as decisões se combinam

1. Para cada trecho entre encontros, o gerador monta as formas de preencher; as **restrições** descartam as inválidas;
   as **preferências** somam custo. Vence o menor custo.
2. **Quem passa**: T e cruz **pelo encaixe** (a parede que passa leva o 54; testa as combinações);
   L pela convenção, podendo desviar se o ganho passar do limiar (D15).
3. Blocos que já existem nas vizinhas mandam no encontro (D5).

## Para criar uma regra nova

1. Antes, veja se não é só um campo novo na tabela de peças ou nos pesos (quase sempre é).
2. Se for mesmo lógica nova: uma classe pequena em `Restricoes/` ou `Preferencias/` implementando `IRegraDeModulacao`,
   com `Id` estável (gravado nas configurações — não mudar depois de publicado) e `PesoDeFabrica = 1`;
   os números vão para a linha. Use `PosicaoNoTrecho` para as perguntas de posição.
3. Uma linha em `RegistroDeRegras.Gerais`, com comentário.
4. Um teste em `tests/.../ModulacaoTests.cs` com o caso combinado.
