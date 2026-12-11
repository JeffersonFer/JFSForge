# Lançamento da 1ª fiada — decisões de projeto

Documento vivo: registra as decisões tomadas, ponto a ponto, antes e durante a implementação.
Referência de comparação: plugin LHAlvenaria (descompilado), mapa em `D:\DECOMPILAR\fonte_descompilada\ARQUITETURA.md`
(os "itens" citados abaixo são as Observações daquele documento).

## Objetivo

Lançar automaticamente a 1ª fiada de blocos a partir das **paredes** do modelo (estrutural ou arquitetônico),
já pensada para a amarração das fiadas de cima.

## Decisões

### D1 — Acionamento
- O usuário **seleciona** as paredes e executa o comando. **Seleção obrigatória**: sem seleção, o comando avisa e não faz nada.
- Haverá também uma **versão sempre ligada** (atualiza ao desenhar/editar), construída sobre o mesmo núcleo.
  Restrições: atua só na parede alterada e vizinhas diretas; nunca apaga nada fora da 1ª fiada marcada da própria parede
  (evita os itens 36, 37, 39 e 40 do LHAlvenaria).

### D2 — Parede estrutural
- Critério único do plugin: `RevitElementoIdentificador.IsParedeEstrutural` (Comentário de tipo = "Estrutural").
- A seleção usa o `ParedeEstruturalFilter`.
- Paredes estruturais **não selecionadas** que encostam nas selecionadas são **vizinhas**: não recebem blocos, mas entram nos encontros.

### D3 — Eixo e espessura
- Eixo = **eixo do núcleo** (camada estrutural do tipo), qualquer que seja a linha de localização.
- Espessura = **largura do núcleo** (não a largura total). Paredes com acabamento não mudam de espessura (item 38).
- A parede **não é movida**; o eixo só é calculado. Permite usar o modelo do arquitetônico como base.
- Encontros também usam os eixos do núcleo.
- Núcleo sem família de bloco correspondente (ex.: 11,5 cm) → parede ignorada, com aviso.

### D4 — Parede que já tem 1ª fiada
- Antes de qualquer cálculo, para cada parede selecionada que já tem blocos: centraliza a vista, destaca temporariamente
  (sem gravar no modelo) e pergunta: **Processar / Pular / Processar todas as restantes / Pular todas as restantes**.
- Todas as perguntas acontecem antes do cálculo; depois calcula e cria numa única operação (um Ctrl+Z desfaz).
- Ao refazer, apaga **somente** blocos da 1ª fiada daquela parede.

### D5 — Processamento local (o modelo é o estado)
- Nenhum plano é guardado fora do modelo: o estado são os blocos existentes.
- Processar uma parede = decidir **só ela**; os blocos das vizinhas são **restrições**.
  - Vizinha com blocos no encontro → a parede se adapta a quem já passa.
  - Vizinha sem blocos → a parede decide pela convenção (D8) e seus blocos viram a restrição futura da vizinha.
- Várias paredes selecionadas = **fila** de processamentos locais (cada um enxerga o resultado do anterior).
- Voltar numa parede antiga, dois níveis:
  1. **Só ela** — refaz com todas as vizinhas fixas.
  2. ~~**Ela e arredores**~~ — descartado (decisão do usuário): a parede editada já reconhece os arredores; para
     inverter quem passa, limpar as duas paredes e rodar de novo. Edição fica para as futuras ferramentas de edição.
- Conjunto considerado: paredes estruturais na mesma faixa de altura da 1ª fiada (descarta outros pavimentos)
  e próximas em planta (caixa + margem).

### D6 — Dono do bloco
- **Verdade = geometria**: o dono geométrico é a parede que reconhece o bloco na cascata já existente
  (`DeteccaoBoundingBox` → `DeteccaoOrientacaoVetores` → `DeteccaoSolidOrigin`).
  O teste de vetor face resolve blocos quadrados (19×19).
- **Marca = registro** (Extensible Storage, sobrevive a salvar/fechar/reabrir), dois campos:
  - `ParedeUniqueId` — parede dona;
  - `BlocoUniqueId` — UniqueId do próprio bloco ao ser marcado (se diferente do atual → é cópia → marca inválida).
- Acesso do esquema: `AccessLevel.Vendor` (ligado ao VendorId do .addin). GUID do esquema fixo e nunca alterado.
- Tolerância de paralelismo: valor **configurável** (ver D9), com padrão de fábrica no código
  (ex.: `ToleranciaParalelismoGraus = 0.5`), substituindo o `IsAlmostEqualTo(XYZ.Zero)` atual.

### D7 — Serviço de conferência de donos
- Compara marca × dono geométrico, parede por parede.

| Caso | Ação |
|---|---|
| OK | nada |
| Cópia (`BlocoUniqueId` ≠ atual) | automática: regrava com o dono geométrico |
| Dono apagado, bloco dentro de outra parede | automática |
| Mudou de parede (movido) | automática |
| Sem marca, dentro de uma parede | automática: adota |
| Órfão (nenhuma parede reconhece) | pergunta: excluir / manter sem dono / mostrar |
| Ambíguo (duas paredes reconhecem — sobreposição) | pergunta, salvo se o dono gravado for um dos candidatos |

- Roda ao final dos comandos (paredes tocadas + vizinhas) e por um botão próprio "Conferir blocos".
- Não roda como IUpdater.
- A verificar na implementação: alteração de Extensible Storage em elementos dentro de grupos
  (se não for possível, blocos agrupados usam só o dono geométrico).

### D8 — Encontros: grafo de nós
- Escopo: encontros a **90° e oblíquos**.
- Substitui a classificação do `ColetarCorpusCommand.ObterPontosDeParede` (PI/PIL/I/PF/PFL), que não distingue
  L × pé de T, cabeça de T × cruz, não detecta pé de T parado na face, cruz de 4 paredes, emendas colineares, oblíquos.
- Montagem:
  1. Pontos candidatos: pontas e interseções dos eixos do núcleo, inclusive pontas "quase encostadas"
     (até meia espessura + tolerância do eixo da outra).
  2. Agrupamento de pontos próximos (tolerância calibrável) em **nós**.
  3. Cada nó tem **braços** (parede, direção saindo do nó, termina ou atravessa).
  4. Classificação por nº de braços e ângulos:

| Braços | Ângulos | Tipo |
|---|---|---|
| 1 | — | ponta livre |
| 2 | 180° | continuação (parede dividida = uma linha) |
| 2 | 90° | L |
| 2 | outro | L oblíquo |
| 3 | 90°/180° | T (identificando a cabeça) |
| 4 | 90° | cruz (de 2 ou de 4 paredes) |
| 3+ | outros | nó oblíquo / irregular (aviso) |

  5. Trechos de cada parede = pedaços entre nós consecutivos (alimenta `SegmentadorDeTrechos` / `TrechoDados`).
  6. Amarração existente (blocos perpendiculares a 9 e 29 cm) vira atributo do nó: quem passa hoje na 1ª e na 2ª fiada.
- Fica no **Core** (sem Revit), com testes por casos sintéticos.

### D9 — Configurações
- Janela **"Configurações da 1ª fiada"** (página React via `ReactWindow`), aberta por um botão "Configurar" ao lado do comando.
- **Quem passa na 1ª fiada** (quando nenhuma das paredes do encontro tem blocos), por tipo de nó:

| Nó | Opções |
|---|---|
| L | horizontal · vertical · a mais longa · a mais curta |
| T | a cabeça (contínua) · o pé |
| Cruz | horizontal · vertical · a mais longa |
| Oblíquo | a mais próxima da horizontal · a mais longa |
| Desempate | a mais antiga · menor Id |

- **Tolerâncias** também ficam na janela, numa seção "Avançado", cada uma com faixa válida (mín./máx.) e botão para voltar ao valor de fábrica.
  Ex.: paralelismo (graus), agrupamento de pontos em nós (cm), ponta "quase encostada" (cm), margem do conjunto de vizinhas (cm).
- **Padrão de fábrica**: valores definidos no código (Core), usados quando não há configuração gravada e pelo botão "Restaurar".
- **Duas camadas de gravação**, prioridade projeto → meu padrão → fábrica:
  1. **Projeto**: dentro do .rvt (Extensible Storage num elemento de dados); viaja com o arquivo.
  2. **Meu padrão**: JSON em `%APPDATA%\JFSForge\`, por usuário; ponto de partida para projetos sem configuração.
- **Trecho que não fecha no módulo** (passos de 5 cm), opção configurável:
  a) folga na ponta livre (até X cm), com aviso · b) distribuir nas juntas (até X cm por junta), com aviso · c) não lançar o trecho, com aviso.
- **Regras de modulação** (D10) aparecem na janela automaticamente: ligar/desligar e peso de cada uma.
- Botões: Salvar no projeto · Salvar como meu padrão · Restaurar padrão de fábrica.
- Formato com **número de versão**; opções novas assumem o valor de fábrica ao abrir configurações antigas.
- Mudar a configuração afeta só processamentos futuros (D5).
- Core: classe `ConfiguracaoPrimeiraFiada` (dados + fábrica, sem Revit). Revit: serviço de leitura/gravação das duas camadas.

### D10 — Regras de modulação plugáveis
- Objetivo: poder testar, propor, acrescentar e retirar regras sem mexer no resto do código.
  O conjunto inicial parte das regras do LHAlvenaria e será revisto (há regras com as quais o usuário não concorda).
- Separação em duas etapas:
  1. **Gerador de candidatos** (fixo, simples): monta as sequências de peças possíveis para um trecho, dadas as bordas e as peças disponíveis.
  2. **Regras** (plugáveis): avaliam cada candidato. Vence o de menor custo.
- Dois tipos de regra:
  - **Restrição** (eliminatória): descarta o candidato (ex.: "no canto em L em que a parede passa, a ponta é um 34").
  - **Preferência** (pontuação): soma custo × peso (ex.: "menos compensadores", "compensador na ponta livre").
- Cada regra é uma classe pequena, num único diretório do Core, com: Id, nome, descrição, tipo, peso padrão de fábrica.
  Um único arquivo de **registro** lista as regras ativas no código; incluir/remover regra = uma linha.
- A janela de configurações (D9) lista as regras do registro automaticamente: ligar/desligar e ajustar peso.
- Cada regra testável isoladamente; o relatório mostra, por trecho, quais regras decidiram a escolha.
- **Revisão com o usuário (1ª rodada)** — organização para manutenção (ver `Regras/LEIA-ME.md`):
  - A preferência das peças virou **tabela de números no arquivo da linha** (`Linha14x39.CustoDasPecas`): custo de cada peça
    no trecho, na quina do L e na ponta livre; peça proibida na quina = `null`; aviso; máximo por trecho.
  - Ordem combinada (linha 14): **39** (alvo) → **34 e 4** (o mínimo possível; o 34 também como enchimento) → **9**
    (último caso) → **54 na quina do L** (raro) → **19 no trecho** (quase nunca, com aviso). O **19 é a peça da ponta
    livre** (custo zero ali). Na quina do L valem **34, 39 e 54**. O 4 pode ficar junto da quina (na amarração).
  - Pastas: `Regras/Restricoes`, `Regras/Preferencias`, `Regras/Amarracao`, `Regras/QuemPassa`.
  - Saíram (substituídas pela tabela): menos compensadores, miolo de inteiros, peça especial fora do lugar,
    compensador longe do canto; "canto na ponta que passa" virou "peça permitida na quina" (lê a tabela).
  - **Compensadores (4 e 9) nunca lado a lado**: restrição (`CompensadoresNuncaVizinhos`).
  - **Compensador ao lado do 54: evitar ao máximo** (tabela `AoLadoDo54` = 200 — acima do 54 na quina e do 9, abaixo do
    19 no trecho). Vale para o 54 fixo do T/cruz e para um 54 dentro do trecho.
  - **4 e 9**: nunca na ponta livre (tabela: `null` na ponta livre); **empurrados para o meio da parede**
    (tabela `ForaDoMeioDaParede` = 50; substitui "compensador fora do miolo", que fazia o contrário); o gerador aceita
    até 2 especiais no meio, separadas por um inteiro. Exceção: o **4 pode ficar na amarração do L** (ponta que para
    num L, perpendicular ao bloco que entra no nó). O **9 nunca perpendicular ao 54** (`NuncaEncostadaNo54`: ponta que
    para num T ou numa cruz). Os trechos guardam o tipo de nó de cada ponta (`NoDoInicio`, `NoDoFim`).
    Limitação: o 54 usado como quina de L não é visto pela outra parede (ela não sabe qual peça fez a quina).
  - **9 encostado na quina do L: raríssimo** (tabela `EncostadaNaQuina` = 250); o 4 é permitido. Vale ao lado da peça
    da quina (parede que passa) e na ponta que para no L (perpendicular à quina).
  - **Arrumação final** (resultado idêntico, conferido em 4 plantas): todos os números no arquivo da linha, em três seções
    — PEÇAS (`CustoDaPeca` com campos nomeados), PESOS (`PesosDaLinha`: por peça, folga, amarração) e LIMITES
    (`LimitesDoGerador`). As regras não guardam números (`PesoDeFabrica` = 1, só multiplicador da configuração).
    Uma regra por arquivo; `Regras/PosicaoNoTrecho.cs` concentra "quina", "meio", "ao lado do 54"…
  - Ficaram para revisar depois: menos peças (1), folga mínima (4/cm). Linha 19: tabela provisória, ainda não revisada.

### D11 — Aberturas e elementos estruturais
- Pré-requisito: o usuário insere **portas, janelas, vigas e pilares antes** de lançar a 1ª fiada.
- A modulação é **contínua através das aberturas** (o trecho não é cortado nas portas).
- Aberturas e obstáculos entram como **dados do trecho** (já existe `AberturaNoTrecho` em `TrechoDados`), disponíveis para as regras —
  permite criar regras específicas (ex.: junta alinhada ao batente, sem compensador junto ao batente).
- O recorte dos blocos nas aberturas fica com o **CompatibilizadorBlocos** existente (a ser refinado depois), rodado em seguida.
- **Pilares e vigas de concreto**: fora da modulação por enquanto; o usuário vai pôr a lógica deles no
  CompatibilizadorBlocos depois. (Quando entrarem: os blocos param na face do pilar.)
- As regras das aberturas na modulação estão em **D17**.

### D12 — Famílias de bloco
- Convenções já usadas no plugin: categoria Modelo genérico, Comentário de tipo "Bloco"; parâmetros de tipo `Largura` e
  `Comprimento`, de instância `SP_H_BLOCO`; família baseada em ponto, girada pelo vetor Hand; origem no centro do bloco em planta
  e na base da junta (o bloco começa 1 cm acima do ponto de inserção).
- Linhas suportadas desde a 1ª versão: **14 e 19**.
- **Catálogo de peças** no Core: (espessura, comprimento) → nome do tipo. Fábrica:
  - 14: TBL4X19 · TBL9X19 · TBL14X19 · TBL14X34 · TBL14X39 · TBL14X54
  - 19: TBL19X4X19 · TBL19X9X19 · TBL19X19 · TBL19X39 (nomes a confirmar no template)
- O catálogo aparece na janela de configurações (D9), editável; tipo ausente no projeto → aviso, e a peça fica indisponível para o gerador.
- O CompatibilizadorBlocos será refinado depois (inclusive para a linha de 19).

### D13 — 2ª fiada: previsão e consolidação
- **Atualizado pela D18:** a 2ª não é mais montada do zero; é a 1ª defasada. Continua valendo: a 2ª avalia a 1ª, a
  inversão de quem passa e a mesma função na previsão e no botão 2ª Fiada.
- **Previsão**: a 2ª fiada é calculada só em memória (Core) para avaliar cada candidato de 1ª fiada; nada é criado.
  - Inverte quem passa em cada nó (L: quem passou para na face com junta; quem parou passa com a peça de canto; T: idem para cabeça/pé).
  - Preenche o miolo com o mesmo gerador e as mesmas regras (D10).
  - Regras de amarração entre 1ª e 2ª (ex.: junta a prumo < 3 cm = restrição; sobreposição pequena = preferência) entram no sistema plugável.
  - O candidato vence pela soma dos custos da 1ª e da 2ª.
  - Se a vizinha já tem 2ª fiada consolidada, a previsão a respeita (o modelo é o estado).
- **Consolidação**: criação real da 2ª fiada, em comando próprio, posterior, usando **a mesma função** da previsão.

### D14 — Linhas de bloco extensíveis
- As regras falam em **papéis de peça**, não em medidas: inteiro, meio, canto, T, compensadores.
  Cada linha define qual peça cumpre cada papel (ex.: canto = 34 na linha 14; 39 na linha 19, pois 19 é meio módulo).

| Papel | Linha 14 | Linha 19 |
|---|---|---|
| inteiro | 39 | 39 |
| meio | 19 | 19 |
| canto | 34 | 39 |
| T | 54 | a definir |
| compensadores | 4, 9 | 4, 9 |

- **Um arquivo por linha** (`Linha14.cs`, `Linha19.cs`): espessura, módulo, altura da fiada, junta, peças com papéis e **regras próprias**
  (somadas às regras gerais; podem desligar regras gerais).
- **Registro de linhas**: nova linha = novo arquivo + uma linha no registro; gerador, previsão, janela e catálogo (D12) passam a conhecê-la.
- Estrutura prevista no Core:

```
Core/PrimeiraFiada/
  Linhas/      Linha14.cs · Linha19.cs · RegistroDeLinhas.cs
  Regras/      Restricoes/ · Preferencias/ · Amarracao/ · QuemPassa/ (regras próprias ficam junto da linha)
  Gerador/     GeradorDeCandidatos.cs
  Previsao/    PrevisaoSegundaFiada.cs
```

### D15 — Otimização local de quem passa (com limiar)
- Escopo: só os **encontros livres da parede processada** (vizinha sem blocos). Até 2^k combinações (k normalmente ≤ 4 → ≤ 16).
  Sem busca global (diferente do LHAlvenaria, item 36).
- **T e cruz pelo encaixe** (revisão com o usuário): no T e na cruz não há convenção nem limiar. A parede que passa leva
  o 54 centrado; na cruz, a 2ª fiada inverte e o 54 aparece na outra direção. T: testa a cabeça com o 54 ou o pé amarrado
  (e as combinações quando há vários T) e fica o que fecha melhor; a 2ª fiada é sempre o inverso. A inversão do T não
  aparece como desvio. O limiar abaixo vale só para o L.
- Modo padrão **3 — otimização com limiar**: segue a regra do D9 e só desvia se o ganho (custo das regras D10 + previsão D13)
  superar o limiar configurado.
- O limiar vale **por encontro**: cada desvio precisa ter ganho marginal (custo sem ele − custo com ele) acima do limiar.
  Entre todas as combinações testadas fica a de menor custo em que o conjunto ganha da regra por mais que o limiar
  e cada desvio, sozinho, também (garante que nunca fica pior que a regra). Com mais de 10 encontros livres, desfaz
  os desvios mais fracos um a um.
- **Limiar de fábrica 100** (calibrado em 4 plantas de referência). Ganhos observados: 30–88 em encontros que tiram
  menos de duas juntas fracas, 160–448 nos que tiram de 3 a 9. Com 50 ou 100 o resultado é o mesmo; 100 fica no meio do vão
  e aguenta melhor a recalibração dos pesos. Em nenhuma planta houve junta a prumo nem seguindo só a regra (a inversão
  da 2ª fiada já evita): os desvios servem para melhorar a amarração fraca.
- Modos na janela de configurações: 1 só a regra · 2 otimização livre · 3 otimização com limiar (padrão); limiar configurável.
- O relatório lista cada desvio da regra e o motivo (ex.: "canto A–C: regra 'A passa'; escolhido 'C passa' — evita meio-bloco em A").
  O usuário pode impor a regra limpando as paredes do encontro e rodando de novo (D5).
- Observação: a escolha é gulosa (melhor para a parede atual); a ordem de processamento influencia o resultado — aceito por projeto.

### D16 — Paredes fora do módulo: juntas variáveis
- Decisão do usuário: **nunca deixar trecho sem bloco**. A diferença que nenhuma combinação de peças fecha (menos que o
  menor passo: 5 cm na linha 14) vai para as **juntas**, para mais ou para menos, distribuída por todas as juntas do
  trecho (entre peças e as das pontas encostadas num encontro ou num 54). As juntas nunca fazem o papel de um 4 ou 9:
  paredes modulares não mudam (conferido peça a peça em 3 plantas).
- Faixa ideal da junta **0,5 a 2 cm**; fora dela só em último caso (custo alto, aviso). Limites aceitos 0,3 a 4 cm.
  Faixa e limites na configuração (`OpcoesForaDoModulo`); custos nos pesos da linha (`PorCentimetroDeJuntaVariavel` = 10,
  `JuntaForaDaFaixaIdeal` = 300). Padrão de fábrica: `DistribuirNasJuntas` (as opções folga na ponta livre e não lançar
  continuam disponíveis).
- No Revit, as paredes com juntas variáveis ficam **vermelhas na vista ativa** (Sobrepor gráficos › Por elemento) e o
  aviso final lista cada uma com a junta usada. Ao rodar de novo numa parede que passou a fechar, a marca vermelha
  (só a nossa) é retirada.

### D17 — Aberturas (portas e janelas) na modulação das fiadas 1 e 2
- A modulação continua **contínua** por cima do vão (D11) e o **CompatibilizadorBlocos recorta depois**; mas a modulação
  já é escolhida pensando no recorte. Vale para **portas e janelas** (as fiadas ímpares repetem a 1ª e as pares a 2ª até
  a altura da janela, então o batente da janela depende das fiadas 1 e 2).
- **No batente, do lado de fora**, sobra sempre um bloco bom, de dois jeitos:
  - junta exatamente no batente e um **39, 34 ou 19** inteiro faceando; ou
  - um bloco atravessando o batente de modo que o recorte deixe **19, 34 ou 39** do lado de fora.
  - **54 faceando**: muito raro, só sem alternativa. **4 e 9 nunca faceiam o batente.**
- **Compensadores vão para dentro do vão**, onde somem no recorte — mas sempre com moderação, em qualquer lugar da
  modulação. Janelas também puxam compensadores para baixo delas por padrão (configurável).
- **Vão perto de um nó** (a distância entre o nó e o batente é menor que um 19 com a junta): ali valem compensadores e
  combinações deles — portas a 5, 10 ou 15 cm do nó são comuns. *(D24: combinações sim, mas nunca dois compensadores colados —
  sem bloco entre eles, a sobra vai para as juntas.)*
- **Ajuste de juntas para acertar o batente**: só na junta ao lado da peça do batente; se passar de 2 cm, distribui
  pelas juntas da zona de fora (como D16). Nos dois casos a parede é pintada (D16). A maioria dos vãos já fecha com a
  modulação; os que não fecham se comportam bem com juntas variáveis.
- Pilares e vigas: fora desta decisão (D11).
- **Chave "Considerar portas e janelas na modulação"** (configuração, padrão ligada): desligada, os vãos não chegam aos
  trechos e o lançamento é exatamente o de uma parede sem aberturas (teste). Ligada, tudo como descrito acima.
- **Revisão depois do 1º teste no Revit** (pedido do usuário): o 19 do batente é sempre o compatibilizador que põe —
  nenhum 19 inteiro lançado pela modulação, nem no batente (continua proibido no meio). Por fora do batente: bloco
  inteiro **faceando exatamente** (39 ou 34; 54 raro), com o bloco de dentro do vão a 1 cm do batente e o ajuste entre
  os blocos de dentro; ou bloco **atravessando** de modo que o recorte deixe 19, 34 ou 39. Lógica do
  CompatibilizadorBlocos: a sobra vira uma peça só em 17–23 (19), 32–37 (34) e ≥ 37 (39); entre 23 e 32 vira 19 + 4
  ou 19 + 9 (ruim); a peça vai encostada no batente e a diferença para a junta de fora, que precisa ficar na faixa
  ideal (aceita: último caso, paga "junta fora da faixa ideal"). Colunas separadas na tabela: "Faceando batente" e
  "Sobra no batente". Bloco terminando antes do batente (afastado) é fora da regra.
- Futuro (pedido do usuário): comando que tira a pintura de aviso de juntas de todas as paredes.
- Pintura: fica como está (decidida a cada lançamento pelo resultado da modulação). Marca gravada na parede foi
  descartada: o usuário pode mexer nos blocos à mão e a marca ficaria errada.
- Etapas: **A ✅ leitura** — `LeitorDeAberturas` (Revit) lê portas e janelas hospedadas como o CompatibilizadorBlocos
  mede (centro no ponto de inserção, largura e altura do tipo) e entrega `AberturaNaParede` (Core) no
  `EixoDeParede.Aberturas`; o relatório da 1ª fiada lista cada abertura e quais fiadas ela corta. **B ✅ posição** — `AberturasDaLinha` leva os vãos da parede para a linha e para cada `SegmentoDeModulacao`
  (`Vaos`, `NumeroDaFiada`; entram na chave do cache); `PosicaoNoTrecho.Batentes` mede cada batente pelo lado de fora
  (faceando, atravessando com a sobra, vão perto do nó quando a zona de fora é menor que meio bloco + junta) e
  `VaoQueContem` acha a peça inteira dentro do vão. Uma peça só "passa" do batente quando avança mais que uma junta.
  **C ✅ regras** — lugares novos da peça `NoBatente` e `NoVao` (colunas na tabela, lidas por
  `CustoDasPecasNoTrecho`); regra `PecaNoBatente` (sobra do recorte vira 19/34/39 se a diferença couber na junta
  ideal; senão `PecaRuimNoBatente` = 500 com aviso, sem eliminar); dentro de vão que corta a fiada e no espaço de vão
  colado no nó não valem "fora do meio", "ao lado do 54" e "encostada na quina" ("compensadores vizinhos" passou a valer em todo lugar, D24); juntas
  dentro de vão que corta a fiada não contam na amarração; opção `Aberturas.CompensadoresSobJanelas` (padrão ligada);
  formato da configuração 2 (gravações antigas recebem as colunas novas de fábrica). **D ✅ gerador** — `GeradorComVaos`
  soma candidatos ao gerador do trecho inteiro: corta o trecho nos batentes (âncoras) em zonas de fora e de dentro do
  vão; em cada âncora testa a peça faceando (39, 34, 19, 54) ou um inteiro atravessando que deixa 19 ou 34; cada zona
  é preenchida pelo gerador e pelas regras de sempre (busca em feixe, zonas reaproveitadas por configuração); batente
  sem solução pode ser pulado (os outros continuam acertados). O candidato guarda a largura de cada junta
  (`Candidato.ComJuntas`, `JuntasVariaveis()` só as à vista; juntas dentro de porta não contam nem pintam). Na zona de
  fora a diferença vai inteira para a junta ao lado da peça do batente se ela ficar na faixa ideal; senão é
  distribuída. Regra `AjusteNaJuntaDoBatente` (peso `JuntaAlteradaLongeDoBatente` = 2) desempata a favor disso.
  Batentes ainda fora da regra nas plantas do usuário são geometricamente impossíveis (ex.: 32 cm até a ponta livre).
  Tempo: planta aleatória ~3 s → ~5,5 s; modular ~1 s → ~2,8 s (a melhorar). As configurações (etapa E) entraram junto com C e D. Próximo: teste no Revit com as plantas do usuário.

### D18 — 2ª fiada é a 1ª defasada (substitui a montagem "do zero" da D13)
- Conceito do usuário: a 2ª fiada é a **1ª deslocada meio bloco** (a **defasagem**; 20 cm na família 14×39) para a
  esquerda ou para a direita, paralela à parede; depois se corrigem os nós (no T e na cruz o 54 passa para a outra
  parede, como já faz a inversão de quem passa) e as **aberturas** (regra do batente, D17).
- O algoritmo testa **as duas direções**, completa as pontas e os batentes com o gerador e as regras de sempre, e fica
  com a melhor (regras + amarração com a 1ª). **Sempre defasada**: sem volta ao método antigo, mesmo em trecho curto.
- Direção escolhida **por trecho** (entre nós; economiza peças especiais) ou **para a parede inteira** (a linha de
  modulação toda, como se faz à mão): opção na configuração.
- **Defasagem por linha de blocos** na configuração (Avançado), fábrica 20 cm nas linhas 14 e 19 — família nova, valor
  novo.
- Vale nos dois caminhos: a previsão da 2ª junto com a 1ª (botão 1ª Fiada) e o botão 2ª Fiada (a 1ª vem dos blocos do
  modelo, com as edições e o recorte do compatibilizador).
- **Implementado** (falta o teste no Revit):
  - Configuração: `LimitesDoGerador.DefasagemDaSegundaFiadaCm` (Avançado › Limites, por linha) e
    `SegundaFiada.Direcao` (`PorTrecho` padrão / `ParedeInteira`, em Geral › Fiada).
  - `PreenchedorDeZonas`: preenche pedaços de um segmento (gerador + regras) e monta o segmento a partir de zonas e
    peças decididas; usado pelo gerador das aberturas e pela 2ª defasada. Sem estado global: a trava estática e o cache
    global saíram (flag `acertarBatentes` e o `CacheDeModulacao` do planejamento); zona vazia com tipo próprio.
    Resultado das plantas com aberturas idêntico ao de antes da troca (conferido peça a peça).
  - `GeradorDaSegundaDefasada` (por trecho): peças da 1ª deslocadas que cabem inteiras ficam; batente que a defasagem
    quebra tira as peças a até um módulo dele; pontas e buracos refeitos pelo preenchedor; se uma restrição pega a emenda
    (ex.: compensadores vizinhos) saem as peças da borda das zonas e refaz. Sem solução: trecho do zero, com aviso.
  - `EscolhaDaSegundaDefasada`: testa os dois lados, escolhe por trecho ou parede inteira (regras + amarração), guarda
    os trechos no cache do planejamento. A previsão escolhe só a 1ª (a 2ª sai dela); o botão 2ª Fiada lê a 1ª dos blocos
    do modelo e usa a mesma função (teste: dá a mesma 2ª da previsão). Relatórios mostram o lado (→ ←) de cada trecho.
  - Tempo: aleatória ~8,5 s, modular ~4,8 s (antes ~6 s e ~3 s) — a otimizar depois.
- **Com portas e janelas (10/12/2026): a defasagem vence o acerto do batente.** Não pode haver junta a prumo com a 1ª,
  nem na linha do batente (uma das fiadas atravessa e o compatibilizador corta); peças especiais o mínimo possível; junta
  a prumo só se a parede não tiver nenhuma outra solução (raríssimo). `EscolhaDaSegundaDefasada.MelhorVariante` monta
  cada trecho acertando os batentes e com a 1ª deslocada atravessando-os, e fica o de menor custo (regras + amarração).
  Detalhes e o caso real (PAR4): `docs/segunda-fiada-com-aberturas.md`.

### D19 — Completar fiadas (até o topo da parede)
- Parte das paredes com 1ª e 2ª fiada no modelo. **Apaga tudo acima da 2ª** (com pergunta) e repete as fiadas para cima
  **sempre alternando a 1ª e a 2ª** (ímpares = 1ª, pares = 2ª), copiando os blocos do modelo (com as edições do
  usuário), até o topo da parede. Nunca deixa fora do padrão.
- Conta por parede: fiadas inteiras = altura ÷ altura da fiada (20 cm, configuração — a mesma fonte de sempre); a
  **sobra** vira **uma fiada especial**, de bloco = sobra − 1 cm de junta, nunca maior que a fiada normal.
  - Sobra que dá o **bloco de 11** (fiada de 12 cm): os blocos da fiada especial recebem `BLOCO11 = sim`.
  - Outra sobra: os blocos recebem a altura do bloco em `SP_H_CANALETA`, `SP_H_CANALETA2` e `SP_H_BLOCO`.
  - Sobra pequena demais para um bloco: fica **sem bloco**, e o card mostra isso **como erro**.
- **Tela com cards** (mesmo design system da janela de configurações): **um card por altura de parede** (paredes de
  mesma altura juntas), com quantas fiadas cabem, a sobra e, se houver fiada especial, uma lista para escolher **em
  qual fiada** ela entra (só acima da 2ª). Paredes de alturas diferentes = mais cards.
- Ordem recomendada: 1ª → 2ª → **completar** → compatibilizador (copiar fiadas já recortadas levaria os recortes das
  portas para cima delas).
- **Implementado** (falta o teste no Revit):
  - Core `Completar/CalculoDasFiadas` (fiadas inteiras, sobra, fiada especial, posições acima da 2ª, cota de cada
    fiada) e `AgrupamentoPorAltura` (um card por altura, tolerância 0,1 cm). Configuração `CompletarFiadas`
    (Geral › Fiada): bloco especial 11 cm (BLOCO11) e menor bloco de ajuste 5 cm.
  - Janela `#/completar-fiadas` (design system; componente novo `Selecao`; `JanelaDeConfiguracao` sem navegação).
  - Revit: `CompletarFiadasCommand` (botão "Completar Fiadas" no painel Blocos) + `CopiadorDeFiadas` (copia a 1ª ou a
    2ª do modelo para a cota de cada fiada; na especial preenche `BLOCO11` ou `SP_H_CANALETA`, `SP_H_CANALETA2`,
    `SP_H_BLOCO`; nomes em `ParametrosDoBloco`). Altura da parede = topo da caixa − base. Blocos de cada parede seguem
    o dono geométrico (D6): a quina vai com a parede que a faz.

### D20 — Edição: refazer fiadas parede por parede, na ordem dos cliques (comando removido em 10/12/2026)
- Botão **Edição** (painel Blocos, depois da 2ª Fiada). O usuário escolhe **1ª, 2ª ou 1ª + 2ª fiada** e clica as
  paredes; cada uma é processada **sozinha, na ordem dos cliques**: a parede pronta vira vizinha com blocos para a
  próxima, e os encontros seguem esses blocos (D5). É assim que o usuário controla quem passa sem mexer nas regras.
- Parede que já tem blocos na fiada escolhida é **refeita sem perguntar** (apaga só os dela nessa fiada). Refazendo só
  a 1ª, a 2ª antiga fica e o resumo avisa. A 2ª exige 1ª no modelo (senão a parede fica com erro no resumo).
- **Cores** na vista ativa: **azul claro** = escolhida, esperando; **verde** = pronta. No fim todas voltam à cor de antes,
  e as que ficaram com **juntas variáveis** ficam **vermelhas** (D16). Quando a 1ª foi refeita e a parede agora fecha,
  o nosso vermelho sai; com a 2ª sozinha, não (a parede pode estar vermelha pela 1ª).
- Dois fluxos, na configuração (Geral › Fiada › Edição) — o usuário testa os dois e escolhe o padrão:
  - **Selecionar tudo antes** (padrão por ora): clica todas (ficam azuis), Esc, escolhe a fiada, processa em ordem.
  - **Processar a cada clique**: escolhe a fiada primeiro; cada clique processa na hora; Esc termina.
- Sem relatórios no meio: **só um resumo no fim** (por parede, na ordem: blocos, juntas variáveis, avisos, erros).
- Tudo num `TransactionGroup` assimilado: **um Ctrl+Z desfaz a edição inteira** (cores incluídas). Esc antes de
  processar qualquer parede, ou Cancelar na pergunta da fiada, desfaz as cores e não muda nada.
- **Removido em 10/12/2026:** o botão já tinha saído da faixa; o `EdicaoCommand` e a opção `Edicao.Fluxo` foram
  apagados. Ficam `EdicaoDeParede` (uma parede, sem diálogos; usado pela cadeia do editor de grupos),
  `CoresDaEdicao` (guarda a sobreposição original), `PlanejamentoDasFiadas` (cálculo da 1ª e da 2ª sobre o modelo,
  agora comum aos botões 1ª Fiada e 2ª Fiada).

### D21 — 1ª Fiada em três variações: todas juntas, pela parede inicial, pela ordem
- O botão **1ª Fiada** vira um botão com lista (o último usado fica em cima):
  - **1ª Fiada** — a de sempre: todas as paredes calculadas juntas, com a otimização de quem passa (D15).
  - **1ª Fiada pela parede inicial** — seleciona as paredes e clica a **inicial**; a ordem **espalha pelos encontros**:
    a inicial, as que encostam nela (na ordem dos encontros ao longo dela), as que encostam nessas… (busca em largura,
    Core `Nos/OrdemPelaParedeInicial`). Grupo que não encosta continua pela parede mais perto das já feitas.
  - **1ª Fiada pela ordem** — clica as paredes na ordem desejada (como a Edição).
- Nas duas novas, **cada parede é lançada sozinha, na ordem**, e vira restrição para a próxima (D5): quem passa em
  cada encontro é decidido pela parede que chegou primeiro. Cores da Edição (azul = esperando, verde = pronta; no fim
  as fora do módulo ficam vermelhas).
- Paredes que já têm 1ª fiada: a pergunta Processar/Pular de sempre (D4); as puladas saem da ordem e viram vizinhas.
- **Relatório no fim, com os blocos já no modelo para conferir**: manter a 1ª; manter e lançar a 2ª prevista (gerada
  sobre a 1ª lançada, todas juntas, como o botão 2ª Fiada); copiar o relatório (com o cálculo de cada parede); ou
  **fechar = desfazer tudo**. Tudo num TransactionGroup: um Ctrl+Z desfaz.
- **Implementado** (falta o teste no Revit): `PrimeiraFiadaPelaParedeInicialCommand`, `PrimeiraFiadaPelaOrdemCommand`,
  `PrimeiraFiadaEmSequencia` (fluxo comum), `ParedesEmSequencia` (cliques, cores e resumo, comuns também à Edição).

### D22 — Linha = espessura × comprimento; blocos desligados entre os nós
- A linha de blocos passa a ser identificada por **espessura × comprimento do bloco**: `14x39` (Linha 14 × 39) e
  `19x39` (Linha 19 × 39), arquivos `Linha14x39` e `Linha19x39`. Prepara a **14 × 29**, que entra como outra linha
  com a mesma espessura. Formato 4 da configuração: o que foi gravado como `"14"`/`"19"` (tabelas e catálogo) passa
  para o Id novo na leitura, com os ajustes do usuário.
- **Blocos em uso** (seção nova em Geral, por linha): cada peça tem `UsarEntreOsNos` (tabela de peças). Desligada, a
  peça **nunca é colocada entre os nós**: trecho, quina do L, ponta livre, faceando ou sobra no batente, vão. Os
  geradores usam `LinhaDeBlocos.PecasEntreOsNos`. Continua: a **peça fixa do nó** (54 do T/cruz) e a leitura de blocos
  já lançados. O **inteiro nunca é desligado** (a validação religa).
- Sem os compensadores, a sobra que só eles fechariam vai para as juntas (distribuir nas juntas usa a menor peça em
  uso) ou para a folga, conforme "Fora do módulo".
- **Em aberto (quando entrar a 14 × 29):** como escolher entre duas linhas da mesma espessura — hoje
  `RegistroDeLinhas.PorEspessura` pega a primeira registrada.

### D23 — Edição de nós: inverter a amarração entre duas paredes
- Botão **Edição de Nós** (painel Blocos): clica **duas paredes** e a amarração dos nós entre elas é invertida — no L
  passa a outra parede; no T troca cabeça por pé (o **54 muda de parede**); na cruz passa o outro par (o mesmo inverso
  da 2ª fiada, `InversaoDeQuemPassa`). Um par por execução.
- Que nós (`Nos/NosParaInverter`): se as duas se encontram, os nós entre elas; se não, **os nós de cada uma com a(s)
  parede(s) que encontra(m) as duas** (a terceira que liga). Continuação, ponta livre e nó irregular não têm amarração.
- Cada nó, na vez dele: a vista **aproxima o nó**, as paredes dele ficam **azuis**, espera, **todas as paredes do nó**
  são refeitas e ficam **verdes**, espera. A pausa fica em Configurações › Fiada › Edição (**0 = sem pausa**; fábrica
  1,5 s). No fim as cores voltam (fora do módulo = vermelho) e o zoom volta ao de antes.
- Ao refazer (`Existentes/DecisaoComNoInvertido`): o nó alvo fica com o inverso do que está no modelo (sem blocos ali:
  o inverso da regra); **os outros nós ficam como estão no modelo**, para só o alvo mudar. Se as paredes tinham 2ª
  fiada, ela é **refeita sobre a 1ª nova**.
- Resumo no fim (quem passava → quem passa, blocos por nó). Tudo num TransactionGroup: um Ctrl+Z desfaz.
- **Variação em sequência** (o botão vira lista, como a 1ª Fiada): clica várias paredes até o Esc (ficam azuis); os nós
  de cada parede com a seguinte (pela mesma regra de duas paredes) e depois os nós entre outras clicadas (ex.: a última
  fechando com a primeira) são invertidos um atrás do outro, cada nó uma vez (`NosParaInverter.EscolherEmSequencia`).
- **Implementado** (falta o teste no Revit): `EdicaoDeNosCommand` (fluxo comum), `EdicaoDeNosEmSequenciaCommand`, `EdicaoDeNo`.

### D24 — Compensadores nunca lado a lado, também nas aberturas; 4 e 9 mais raros
- A regra **Compensadores nunca vizinhos** perdeu as exceções das aberturas (dentro do vão de porta, onde somem no
  recorte, e no espaço de um vão colado no nó): causavam problemas no teste. Agora vale em todo lugar — precisando de
  dois ou mais compensadores, eles **alternam com blocos entre eles**; sem como alternar, a sobra vai para as juntas
  (fora do módulo, pintado).
- **4 e 9 um pouco mais raros** (tabela da linha 14 × 39 e da 19 × 39): 4 no trecho 10 → 15 e no vão 5 → 10; 9 no
  trecho 30 → 40 e no vão 10 → 15. Ordem: 39 → 34 → 4 → 9.
- Formato 5 da configuração: quem tinha os custos de fábrica antigos do 4 e do 9 recebe os novos; custo mudado pelo
  usuário fica.
- **Implementado** (falta o teste no Revit): `CompensadoresNuncaVizinhos`, tabelas das linhas, `AjustesDaLinha.AtualizarCustosDosCompensadores`.

### D25 — 34 ao lado de 4 vira um 39
- Regra do usuário: **sempre que um 34 ficar encostado num 4, os dois viram um 39** (34 + junta de 1 + 4 = 39), em
  qualquer ordem e em qualquer lugar (trecho, quina, batente, vão, 2ª fiada defasada).
- A linha declara as fusões (`LinhaDeBlocos.Fusoes`; linha 14 × 39: `FusaoDePecas(34, 4, 39)`) e o próprio
  `Candidato` as aplica ao ser montado, então vale para todos os geradores. O 39 começa onde a primeira peça começava;
  se a junta entre as duas não era a nominal, a diferença vai para a junta seguinte e nenhuma outra peça sai do lugar.
- A fusão deixa candidatos iguais; o avaliador tira os repetidos (`Candidato.Assinatura`), senão eles tomam o lugar
  das alternativas que o planejador usa para amarrar com a 2ª fiada (apareceu como junta a prumo no teste).
- **Implementado** (falta o teste no Revit). Blocos já lançados só mudam quando a parede for refeita.

## Convenções de código

- **Nomes que se explicam**, em português, para variáveis, parâmetros e parâmetros de lambda:
  `tolerancias` (não `tol`), `posicaoNaParede` (não `s`), `espessuraDaOutra` (não `esp`), `parede => ...` (não `p => ...`),
  `indice` (não `i`). Abreviações e letras soltas só em coordenadas matemáticas óbvias (`X`, `Y`).
- Unidades no nome quando não forem óbvias: `...Cm`, `...Graus`.
- Comentários explicam o **porquê** (regra de alvenaria, decisão de projeto), não o óbvio.

## Implementação

| Etapa | Situação |
|---|---|
| 1. Base do Core (linhas, papéis, catálogo, configuração de fábrica, testes) | ✅ concluída |
| 2. Grafo de nós | ✅ concluída |
| 3a. Gerador de candidatos e regras (segmento 1D) | ✅ concluída |
| 3b. Segmentos a partir do grafo + decisão de quem passa (colineares, peça de T fixa) | ✅ concluída |
| 4. Previsão da 2ª fiada e otimização | ✅ concluída |
| 5. Comando no Revit | em andamento: 5a ✅ · 5b criar blocos ✅ · 5c parede com 1ª fiada (D4) ✅ (a marca de dono foi para a etapa 7) · 5d vizinhas como restrição (D5) ✅ · 5e botão e relatório final |
| 6. Gravação das configurações e janela React | ✅ (teste no Revit pendente) |
| 7. Conferência de donos | pendente |
| 8. Versão sempre ligada | pendente |

### Etapa 1 — o que existe
- `src/JFSForge.Core/PrimeiraFiada/Linhas/`: `PapelPeca`, `PecaDaLinha`, `LinhaDeBlocos`, `Linha14x39`, `Linha19x39`, `RegistroDeLinhas`.
- `src/JFSForge.Core/PrimeiraFiada/Catalogo/CatalogoDeTipos.cs`: fábrica a partir das linhas; completa peças ausentes.
- `src/JFSForge.Core/PrimeiraFiada/Configuracao/`: `ConfiguracaoPrimeiraFiada` (+ opções e `Tolerancias` com `FaixaValida`),
  `ConfiguracaoSerializador` (JSON por cima da fábrica, nunca lança exceção, avisa correções).
- `tests/JFSForge.Core.Tests/` (xUnit, mesmas configurações R25–R27): 32 testes.
  Rodar: `dotnet test tests/JFSForge.Core.Tests -c "Debug R25"`.

### Etapa 2 — o que existe
- `src/JFSForge.Core/PrimeiraFiada/Geometria/Vetor2.cs`: ponto/vetor 2D em cm.
- `src/JFSForge.Core/PrimeiraFiada/Nos/`: `EixoDeParede` (entrada: eixo do núcleo, espessura, ordem), `No` / `Braco` / `TipoDeNo` /
  `TrechoDeParede`, `GrafoDeNos` (saída) e `MontadorDeGrafo` (algoritmo).
- Tipos de nó: PontaLivre, Continuacao, L, LObliquo, T, TObliquo, Cruz, CruzObliqua, Irregular (com aviso).
- Cobre: parede desenhada até a face externa, pé de T parado na face, T de três paredes, cruz de duas ou de quatro paredes,
  emendas colineares, pequenos desvios de ângulo, paredes sobrepostas (aviso), espessuras diferentes.
- Limitações conhecidas: nós de Continuação ainda não juntam os trechos numa linha única (fazer na etapa 3);
  comparação de todos os pares (O(n²)) — adequado ao conjunto local (selecionadas + vizinhas).
- 19 testes novos (51 no total).

### Etapa 3a — o que existe
- `Modulacao/SegmentoDeModulacao`: problema 1D (linha, comprimento útil de face a face, tipo de cada ponta:
  Livre · Encontro · Canto · PecaFixa).
- `Modulacao/GeradorDeCandidatos`: para cada combinação de peças especiais (até 2 de cada; T até 1), completa com inteiros,
  trata a sobra conforme "fora do módulo" e varia a posição das especiais (início, fim, no máximo uma no miolo) e a ordem nos grupos.
  Limite de 20 000 candidatos por segmento (aviso se atingido).
- `Regras/`: `IRegraDeModulacao` (Id, nome, descrição, tipo, peso de fábrica, `Avaliar`), `RegistroDeRegras`
  (gerais + próprias da linha − desligadas pela linha; peso efetivo = fábrica × multiplicador da configuração).
- `Modulacao/AvaliadorDeModulacao`: descarta por restrição, soma preferências, escolhe o menor custo (desempate estável),
  guarda os 10 melhores, as parcelas de custo por regra e o motivo quando nada sobra.

| # | Id | Tipo | Peso de fábrica |
|---|---|---|---|
| 1 | canto-na-ponta-que-passa | restrição | — |
| 3 | medidas-dentro-dos-limites | restrição | — |
| 4 | nao-passar-do-comprimento | restrição | — |
| 5 | menos-pecas | preferência | 1 por peça |
| 6 | menos-compensadores | preferência | 10 por compensador |
| 7 | compensador-fora-do-miolo | preferência | 20 por compensador no miolo |
| 8 | compensadores-separados | preferência | 20 por par vizinho |
| 9 | compensador-longe-do-canto | preferência | 15 por ocorrência |
| 10 | miolo-de-inteiros | preferência | 5 por peça especial no miolo |
| 11 | folga-minima | preferência | 4 por cm |
| 15 | peca-especial-fora-do-lugar | preferência | 30 por peça |

- **Regra 15 (nova, não estava na lista inicial)**: os testes mostraram que, sem ela, num trecho reto o 54 (peça de T)
  entrava como enchimento para fugir de um compensador. Peça de canto só na quina da ponta que passa; peça de T só fixada pelo montador.
- Regra 2 (peça de T centrada no pé) fica na etapa 3b, como peça fixa. Regras 12–13 (amarração com a 2ª fiada) na etapa 4.
  Parte "ponta seca rente" da regra 11 depende das aberturas (D11) — fica para quando o contexto tiver as aberturas.
- Pesos de fábrica são provisórios, para calibrar com casos reais.
- 19 testes novos (70 no total).

### Etapa 3b — o que existe
- `Nos/LinhaDeModulacao` + `MontadorDeLinhas`: encadeia trechos colineares ligados por braços opostos (continuação,
  cabeça de T, pares da cruz) numa linha única, com coordenada própria e a parede dona de cada posição.
  Espessuras diferentes não são encadeadas.
- `Modulacao/DecisaoDeQuemPassa.PorRegra`: aplica as regras do D9 por tipo de nó (L, T, cruz, oblíquo, desempate por Ordem).
- `Modulacao/MontadorDeSegmentos`: zíper dos encontros —
  ponta que passa vai até a face externa (Canto); ponta que para fica na face menos a junta (Encontro);
  T com cabeça passando fixa a peça de T centrada no pé (regra 2) e divide o segmento (PecaFixa);
  a linha que não passa num T/cruz é cortada na largura da outra + uma junta de cada lado.
  Encontros oblíquos e irregulares: a parede para na face (distância corrigida pelo ângulo), com aviso — amarração oblíqua não modulada.
  Peça de T que não cabe (pé perto da ponta) → T sem peça de T, com aviso.
- `Modulacao/ModuladorDeLinha` + `PlanejadorDaPrimeiraFiada`: grafo → linhas → segmentos → modulação, com as peças
  finais na coordenada da linha, parede dona de cada peça e posição das juntas (para a etapa 4).
- Aceita uma decisão de quem passa personalizada (para blocos existentes e otimização, etapas 4–5).
- 11 testes novos (81 no total).

### Etapa 4 — o que existe
- `Regras/Amarracao/`: `IRegraDeAmarracao` + `RegistroDeRegrasDeAmarracao`, mesmo esquema de liga/desliga e peso da configuração:

| # | Id | Faixa (distância entre juntas da 1ª e da 2ª) | Peso de fábrica |
|---|---|---|---|
| 12 | junta-a-prumo | < 3 cm | 10 000 por junta |
| 13a | amarracao-fraca | 3 a 15 cm | 50 por junta |
| 13b | amarracao-menor-que-meio-bloco | 15 cm a meio módulo − 0,5 | 5 por junta |

  Preferências, não restrições: quando não há como evitar, a solução fica, com aviso.
- `Modulacao/InversaoDeQuemPassa`: 2ª fiada = quem passa invertido em cada nó.
- `Modulacao/CacheDeModulacao`: segmento igual (linha, comprimento, pontas, descrição) não é recalculado.
- `Modulacao/PlanejadorComPrevisao`:
  - por linha, escolhe entre os 10 melhores candidatos de cada segmento, nas duas fiadas, a combinação de menor custo total
    (1ª + 2ª + amarração), trocando um segmento de cada vez (2 passadas);
  - encontros livres = sem decisão fixa (blocos existentes), com alguém passando pela regra e com parede processada;
    testa as 2^k combinações (k ≤ 10; acima disso, uma inversão de cada vez, com aviso);
  - modos SoRegra / Livre / ComLimiar (D15) e lista de desvios;
  - resultado de cada linha guardado pela combinação de decisões dos nós dela (inverter um canto só recalcula as linhas daquele canto);
  - aceita `paredesProcessadas` (só elas recebem blocos) e `decisoesFixas` (encontros decididos por blocos existentes).
- Gerador: no máximo 4 peças especiais por segmento (`MaximoDePecasEspeciaisPorSegmento`), sem contar as peças de canto
  que ocupam pontas de canto (uma parede curta com canto nas duas pontas pode precisar de 34 + 19 + 9 + 4 + 34).
- **Desempenho medido** (planta de referência: perímetro 815 × 600 + duas paredes internas → cantos, T e cruz; 6 paredes, 9 encontros livres, 512 combinações):
  15,7 s antes das otimizações → **0,65 s** depois. Suíte inteira: ~1 s.
- 9 testes novos (90 no total).

### Etapa 5a — o que existe
- `src/JFSForge.Revit/Commands/PrimeiraFiadaCommand.cs`: botão "1ª Fiada" no painel Blocos (ícone provisório do Compatibilizar).
  Na 5a era só leitura; desde a 5b o relatório oferece lançar (ver abaixo).
  - Seleção obrigatória (D1): usa as paredes estruturais já selecionadas; se não houver, pede a seleção; cancelou → avisa e sai.
  - Configuração de fábrica (a gravada vem na etapa 6). Blocos existentes ainda não são considerados (5c/5d).
- `src/JFSForge.Revit/Services/PrimeiraFiada/LeitorDeParedes.cs` (D3):
  - eixo do **núcleo** = linha de localização deslocada até o centro do núcleo, para qualquer linha de localização
    (centro, centro do núcleo, faces de acabamento, faces do núcleo); o lado externo é o `Orientation` da parede;
  - espessura = soma das camadas do núcleo (tipo sem núcleo → largura total, com aviso);
  - ignora com aviso: paredes curvas, empilhadas e tipos sem camadas; Id e Ordem = `ElementId`;
  - vizinhas (D2, D5): estruturais não selecionadas, na caixa das selecionadas + `MargemDeVizinhasCm`, que cruzam a faixa
    de altura da 1ª fiada (base + 1 cm até base + 19 cm) de alguma selecionada.
- `RelatorioDaPrimeiraFiada.cs`: resumo + detalhes (eixos lidos, vizinhas, encontros e quem passa, peças por linha
  como "34 + 39×7 + 19", 2ª prevista, amarração, desvios e avisos).
- Compila em R25, R26 e R27. **Primeiro teste no Revit** (8 paredes, sala 440×240 com internas): eixos, núcleo e encontros
  corretos. Mostrou: (1) parede interna 2 cm fora do módulo (113 cm do eixo do canto) → linha do T sem modulação;
  (2) limite de especiais bloqueava parede curta; (3) modo com limiar podia ficar pior que a regra; (4) o relatório
  não mostrava a 2ª fiada incompleta. (2), (3) e (4) corrigidos; (1) em aberto.

### Etapa 5b — o que existe
- `Services/PrimeiraFiada/LancadorDeBlocos.cs`: cria as peças planejadas, uma transação só (um Ctrl+Z desfaz).
  - Tipo pelo catálogo (linha + comprimento → nome); prefere tipos de Modelo genérico com Comentário de tipo "Bloco".
    Tipo ausente → aviso e a peça não é lançada.
  - Inserção como no CompatibilizadorBlocos: `NewFamilyInstance(ponto, tipo, NonStructural)` no centro da peça em planta,
    na cota da base da parede dona (origem na base da junta), girada em torno de Z pelo ângulo da linha.
  - Peças de vizinhas que caem na mesma linha não são lançadas (D2).
- Relatório com três opções: **Lançar a 1ª fiada** · **Lançar a 1ª e a 2ª prevista** (só para conferência visual da
  amarração, 20 cm acima) · Copiar o relatório (volta para a janela).
- Linhas que não fecham nem com juntas variáveis (caso extremo) são lançadas só nas partes que fecharam.
- A marca de dono (Extensible Storage, D6) ficou para a 5c, onde passa a ser usada.

### Etapa 5c — o que existe
- Parede selecionada que já tem 1ª fiada (D4): antes de qualquer cálculo, centraliza a vista nela, destaca (seleção, nada
  gravado no modelo) e pergunta **Processar / Pular / Processar esta e todas as restantes / Pular esta e todas as
  restantes** (Cancelar encerra o comando). A seleção original volta no fim.
- Pulada → entra como **vizinha**: mantém os blocos, que mandam nos encontros (D5).
- Processada → na mesma transação do lançamento (um Ctrl+Z desfaz tudo): apaga **só** os blocos da 1ª fiada dela; os da
  2ª fiada (conferência) só quando a 2ª também é lançada, para não duplicar. Dono = geométrico (`BlocoExistente.PorParede`,
  mesma regra do D5: paralelo e com o eixo passando pelo centro).
- O relatório lista as paredes refeitas e as puladas.
- Teste `RefazerUmaParede_ApagaSoOsBlocosDelaERefazIgual`: planta modular lançada parede por parede, depois cada uma de
  três paredes refeita — mesmas peças nos mesmos lugares, sem sobrepor as vizinhas.
- **Teste no Revit aprovado**: editar uma parede e processar a vizinha corrige tudo, 1ª e 2ª fiada.
- A marca de dono (Extensible Storage, D6) ficou para a etapa 7 (conferência de donos), que é quem a usa. Pendência para
  ela: o `VendorId` dos .addin passou a "Jefferson_Fernando_Santana" (sem espaços), para servir ao `AccessLevel.Vendor`;
  conferir com `SchemaBuilder.VendorIdIsValid` ao criar o esquema.

### Comandos Limpar parede e 2ª Fiada — o que existe
- Pedidos do usuário depois da 5c. O "só 1ª" e o "1ª + 2ª" já estavam no botão 1ª Fiada; faltavam:
- **Limpar parede** (`LimparParedeCommand`): apaga **todos** os blocos das paredes selecionadas, de todas as fiadas (pensando
  no comando futuro que completa as fiadas). Dono geométrico entre as selecionadas e as vizinhas: blocos das vizinhas
  (inclusive as quinas que elas fazem) ficam; outros pavimentos ficam de fora pela altura da parede. Pede confirmação
  com a contagem por parede; tira a marca vermelha (só a nossa). Um Ctrl+Z desfaz.
- **2ª Fiada** (`SegundaFiadaCommand` + Core `PlanejadorDaSegundaFiada`): consolidação do D13 para paredes que já têm a
  1ª. Quem passa na 1ª vem dos blocos existentes (de qualquer parede do nó; sem blocos no nó, a regra, com aviso); a 2ª é
  o inverso; cada trecho escolhe, entre os melhores candidatos, a modulação que amarra melhor com as juntas reais da 1ª.
  Parede sem 1ª é ignorada com aviso; parede que já tem 2ª → Processar/Pular (D4) e apaga só a 2ª dela. Juntas variáveis
  marcam de vermelho (só acrescenta; não tira a marca da 1ª).
- Testes: a 2ª gerada sobre a 1ª existente saiu **idêntica à 2ª prevista** nas 16 linhas das plantas modular e aleatória,
  sem junta a prumo; gerar parede por parede dá o mesmo que todas juntas; a 2ª inverte quem passa da 1ª em todo encontro.
- A pergunta Processar/Pular e a seleção obrigatória viraram serviços comuns (`PerguntaDeParedeComBlocos`,
  `SelecaoDeParedesEstruturais`).

### Arrumação do código (resultado idêntico, conferido nas 4 plantas — 1ª, 2ª prevista e gerador da 2ª)
- **Altura da fiada** na configuração (`AlturaDaFiadaCm`, fábrica 20, faixa 10–40): única fonte; saiu da `LinhaDeBlocos`
  e das constantes do lançador e do leitor de paredes.
- **"Bloco"** (Comentário de tipo) só no `RevitElementoIdentificador` (`IsBloco`, `IsTipoDeBloco`).
- **`ParedesDoComando`**: leitura comum aos três comandos (paredes, vizinhas, blocos da 1ª/2ª/todas as fiadas, tornar
  vizinhas, apagar blocos). Mudar como as vizinhas são buscadas ou os blocos são lidos = um lugar só.
- **`EscolhaConjuntaDeCandidatos`** (Core): a escolha das juntas que amarram melhor, antes escrita duas vezes (previsão
  e gerador da 2ª).

### Etapa 6 — o que existe
- **Configuração completa no Core**: além das opções, `ConfiguracaoPrimeiraFiada.Linhas` guarda uma cópia editável da
  tabela de peças, dos pesos e dos limites de cada linha (fábrica = arquivo da linha); os planejadores pegam a linha por
  `configuracao.LinhaPorEspessura` (resultado idêntico com a fábrica, conferido nas 4 plantas). Altura da fiada também
  na configuração. "Proibida" (null) é sempre gravada no JSON. `CamposDaConfiguracao`: faixa, unidade e descrição de
  cada campo e a lista de regras, para a janela (uma fonte só).
- **Gravação** (`RepositorioDeConfiguracao`): projeto = JSON em Extensible Storage num `DataStorage` (GUID fixo,
  acesso público — não depende do VendorId); meu padrão = `%APPDATA%JFSForgeprimeira-fiada.json`. Prioridade
  projeto → meu padrão → fábrica; os três comandos usam a configuração em uso.
- **Janela** (botão **Configurar**, React `#/configuracoes-primeira-fiada`, modal): cabeçalho com espaço para logo e a
  origem em uso; navegação lateral Geral (Encontros, Fora do módulo, Otimização do L, Fiada) · Projeto (Catálogo) ·
  **Avançado** (Regras, Tabela de peças, Pesos, Limites, Tolerâncias). Cada campo com faixa, unidade, validação na hora
  e "voltar à fábrica"; marcas de alterado/erro na navegação; rodapé fixo com estado (salvo / não salvo / inválido) e
  Restaurar fábrica (com confirmação) · Remover do projeto · Salvar como meu padrão · Salvar no projeto (Ctrl+S).
  Cores do padrão do plugin; o resto do visual é novo. Fora do Revit (`npm run dev`) abre com um exemplo de fábrica.
- D9 ajustado: as opções de quem passa no **T e na cruz** saíram da janela (decididos pelo encaixe); a tabela de peças e os
  pesos entraram como seção avançada (pedido do usuário).
- **Manutenção da janela**:
  - Faixas válidas só no Core (`AjustesDaLinha.Faixa*`, `CamposDaConfiguracao.Metadados()`); a janela recebe tudo em
    `metadados` e valida com elas (`validacao.ts`). O Core valida de novo ao salvar.
  - Teste `JanelaDeConfiguracoesTests`: regenera `exemploDeDesenvolvimento.json` (falha se estava velho) e confere que
    todo campo do JSON existe em `tipos.ts`.
  - Design system em `jfsforge-ui-react/src/ui` (tema, Botao, Campo, Grupo, EntradaNumerica, Segmentado, Interruptor,
    Aviso, Abas, Tabela, Diálogo, Notificação, layout `JanelaDeConfiguracao`) — base para refazer as outras janelas.
  - Página: `camposLigados.tsx` liga os componentes à configuração por caminho; uma seção por arquivo em `secoes/`, e
    `secoes/index.ts` é o mapa da navegação (seção nova = arquivo + uma linha).

### Etapa 5d — o que existe
- Motivo: rodando parede por parede, cada rodada otimizava só a própria parede e as rodadas discordavam
  (teste no Revit: blocos sobrepostos num T; no Core, também um canto vazio num L).
- Core `Existentes/DecisaoPorBlocosExistentes`:
  - `BlocoExistente`: centro em planta, direção (Hand), comprimento e largura (cm).
  - `Dono`: parede do encontro paralela ao bloco (`ParalelismoGraus`) cujo eixo passa pelo centro (`AgrupamentoDeNosCm`);
    entre colineares, a que contém o centro. O teste de paralelismo separa blocos quadrados no canto.
  - `QuemPassa`: só em encontros com vizinha (parede não processada). Vizinha com bloco cobrindo o ponto do encontro
    **passa**; vizinha com blocos encostados no encontro mas sem cobrir o ponto **parou** e as demais passam;
    vizinha sem blocos no encontro → livre (regra / otimização, D15). A decisão vira `decisoesFixas` do planejador.
- Revit `LeitorDeBlocosExistentes`: Modelo genérico com Comentário de tipo "Bloco", na caixa das processadas + margem,
  com a origem na cota da base de alguma processada (±3 cm): só a 1ª fiada.
- Relatório marca os encontros decididos "(pelos blocos existentes)". Avisa quando uma parede selecionada já tem blocos
  (ainda não são apagados — 5c — e lançar de novo duplica).
- Teste `ParedePorParede_TodasAsRodadasConcordamENaoHaSobreposicao`: planta modular do Revit, uma parede por rodada,
  nas duas ordens; todas as rodadas concordam em todos os encontros e nenhum bloco sobrepõe outro.
- **Teste no Revit** (parede por parede, plantas aleatória e modular): nada sobreposto e todas as paredes preenchidas.
- Modo "ela e arredores" descartado: a edição do usuário (limpar e rodar de novo) basta; ferramentas de edição virão depois.

## Em aberto (próximos pontos)

- Comando futuro (pedido do usuário, fica para depois): **completar as fiadas** de uma parede até o topo.
- Ferramentas de edição de blocos: tema futuro, em outra etapa.
- A janela de configurações (etapa 6) deve listar também as regras de amarração.
- Calibrar os pesos de fábrica das regras. O limiar 100 foi calibrado com as regras antigas: recalibrar quando a tabela
  de peças estabilizar.
- Revisão das regras: 1ª rodada feita (tabela de peças, quina, T pelo encaixe). Em aberto: onde ficam os 34/4
  ("equilibrados"), regras de posição que ficaram, tabela da linha 19.
- Regra de T para a linha 19.
- Confirmar nomes dos tipos da linha 19 no template.
- Modulação de cada trecho (peças, compensadores, comprimento fora do módulo).
- Portas já inseridas na 1ª fiada.
- Considerar a 2ª fiada na escolha da 1ª.
- Famílias e nomes de tipos de bloco.
- Projeto de testes para o Core.

### Orientação do bloco de 34 (10/12/2026)
- Regra do usuário: o bloco de 34, quando está **num nó ou numa ponta livre**, tem a **esquerda da família** (−X da
  coordenada da família) apontando sempre **para o nó / a ponta**.
- **No batente de porta ou janela é o inverso:** a **direita da família** (+X) aponta para o batente. Se o 34 toca um nó
  e um batente, vale o nó. Fora disso, orientação normal.
- O bloco é lançado pelo centro e girado pelo ângulo da linha (o −X da família aponta para o início da linha). O 34 que
  é a 1ª peça do trecho com ponta em nó ou livre fica assim; o que é a última ganha meia volta (180°). No batente, o 34
  com o batente na face do fim fica assim e o com o batente na face do início ganha meia volta. Ponta de batente
  (zona dentro do vão) não conta como nó. Se ele é a única peça do trecho, vale o início.
- `OrientacaoDasPecas` (Core: `LadoDoNo`, `LadoDoBatente`, `MeiaVolta`), usado por `LancadorDeBlocos.LancarFiada` (1ª, 2ª e
  relançamentos). Cópias do Completar e do agrupador copiam os blocos como estão. Teste: `OrientacaoDasPecasTests`.

### Blocos de 34 divididos nas pontas (10/12/2026)
- Regra do usuário: em trecho **sem portas nem janelas**, os blocos de 34 vão para as **pontas** e se **dividem**:
  4 → 2 + 2, 3 → 2 + 1, 2 → 1 + 1. Vale **por trecho entre nós** (numa parede com um T no meio, cada metade divide os
  seus).
- **Ponta solta** fica com a metade maior: 1 → na ponta solta, 3 → 2 na ponta solta e 1 no nó.
- Preferência forte: `Regras/Preferencias/BlocosDe34NasPontas` (id `blocos-de-34-nas-pontas`, peso na janela de
  configurações), 300 por 34 no miolo ou do lado errado — acima das outras preferências de posição; só uma restrição
  (peça proibida num lugar) ganha dela. Com aberturas a regra não se aplica (os batentes mandam).
- Testes: `BlocosDe34NasPontasTests` (PAR4 sem janelas e parede com ponta solta de 200 a 400 cm, com o 4 e o 9
  desligados para forçar mais 34).

### Peça de T deslocada para não deixar trecho vazio (10/12/2026)
- Caso raro (PAR17): L no canto e T a 50 cm. Com o 54 centrado no T sobravam 29 cm até o canto e nenhuma peça cabia
  (34 longo demais, 19 + 9 = 30 cm, o 4 proibido no canto): canto e trecho ficavam vazios ("trecho sem modulação").
- Regra do usuário: **só quando o trecho ao lado do T ficaria vazio**, o 54 sai do centro do T para o outro lado o
  **mínimo que fecha** — primeiro com junta normal; se nenhum deslocamento fechar assim, o mínimo que fecha com junta
  variável. Na PAR17: 5 cm, 34 de −7 a 27, junta de 1 cm, 54 de 28 a 82 (o T vai de 43 a 57).
- Limite: `LimitesDoGerador.DeslocamentoMaximoDaPecaDeTCm`, **20 cm de fábrica** (o 54 ainda cobre a parede do T
  inteira: 20 + 14 + 20), nunca além do que descobriria a outra parede. 0 = sempre centrado. Fica nas configurações
  (Avançado › Limites do gerador, por linha) e no Acompanhar (grupo "Peça de T", mesma configuração do projeto).
- O 54 que não cabe entre os encontros (sairia da parede ou invadiria o nó vizinho) continua sem peça de T, com aviso,
  como antes — a regra não o desloca.
- Código: `MontadorDeSegmentos.Montar` (`DeslocamentoDaPecaDeT`; só trechos curtos, < 80 cm, são modulados na montagem
  para saber se fecham; passo de 0,5 cm). Aviso no relatório: "a peça de T em … saiu N cm do centro do T…". Testes:
  `PecaDeTDeslocadaTests`.
