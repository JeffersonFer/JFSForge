# Agrupador avançado — famílias de paredes iguais (spec)

Documento vivo, no mesmo formato de `primeira-fiada.md`: registra as regras decididas com o usuário antes de codar.
Status: **spec — nada implementado**. Decisões numeradas G1, G2… para referência no código.

## Objetivo

Permitir que paredes iguais compartilhem o mesmo trabalho (blocos, aço, vergas…) **sem o engessamento dos grupos do
Revit**: o usuário trabalha numa parede (a **mestra**) e o agrupador replica nas iguais (os **membros**), inclusive
quando a edição se propaga pelos nós para paredes vizinhas.

O agrupador é uma **peça de infraestrutura**: quase todas as ferramentas do plugin passam a conversar com ele. Por isso
ele é desacoplado — as ferramentas não sabem o que é um grupo; falam um contrato (G9).

---

## Decisões

### G1 — Convivência e interruptor
- O `Agrupar paredes` atual (1 grupo por parede, com blocos, grautes e aberturas dentro) **continua igual**: projetos
  antigos trabalham assim.
- O agrupador avançado vem **desligado por padrão**, por projeto (storage do documento), e pode ser **desligado a
  qualquer momento**. Desligado = todas as ferramentas se comportam como hoje (cada parede é única).
- Desligar não apaga nada: as famílias ficam gravadas, mas ignoradas. Religar revalida tudo (G6).

### G2 — Pré-requisitos (o agrupador só liga com eles atendidos)
Ao ligar, e antes de cada edição, o agrupador confere e lista o que falta:
1. **Toda parede estrutural tem uma elevação vinculada** (Gerenciador de elevações, `DadosDasElevacoes.Conjuntos`).
   É obrigatório: o modo de edição abre a elevação da mestra (G11) e a orientação de leitura sai dela.
2. **Dono de cada elemento conhecido** — a marca de dono (D6, `ParedeUniqueId` + `BlocoUniqueId`) vale para blocos e
   precisa ser estendida a aço, vergas e contravergas. Sem dono não há o que replicar.
3. **Grafo de nós montável** (`MontadorDeGrafo`) para todas as paredes das famílias: a assinatura usa os nós (G4).
4. **Grupos-fonte saudáveis** (G3): cada grupo contém exatamente uma parede (mais as aberturas dela).

Pré-requisito faltando → o agrupador não liga (ou a edição não abre) e mostra a lista com "ir até" cada problema.

### G3 — Fontes de família (trocáveis)
O núcleo não depende de onde a família veio. Fontes previstas:
- **Grupo nativo com a parede + aberturas** (principal). O Revit garante que as instâncias são iguais; com só a parede
  dentro, o grupo é leve. Aberturas **precisam** estar no grupo (o Revit não hospeda abertura de fora em parede
  agrupada) — e fazem parte da identidade da parede.
- **Detecção por assinatura** e **mestra + herdeiras manual** — plano B para quem modelou solto (fase posterior).

Cada fonte só produz a lista "estas paredes são candidatas a iguais, com estas transformações"; quem decide é G4.

### G4 — Igualdade = geometria + nós (assinatura)
A **assinatura** de uma parede, no referencial dela (independente de posição/rotação), decidida em 09/12:
- **Geometria** — comprimento, altura, aberturas (posição ao longo da parede, largura, altura, peitoril).
  Tolerância **exata: 0,1 cm**. O tipo de parede do Revit **não entra**: no modelo de alvenaria a parede só serve à
  programação, e o grupo já garante a igualdade.
- **Nós** — em cada nó da parede, só uma coisa: **a 1ª fiada amarra ou não** (quem passa). Tipo de nó, peça da vizinha,
  espessura e ângulo da vizinha **não entram**.
- **Interferências** — lajes/patamares que cortam fiadas **fazem parte** da assinatura: membro com interferência
  diferente da mestra **diverge**.

**Não existe subfamília.** Assinatura diferente dentro de um grupo = grupo **divergente**: o trabalho é interrompido e o
usuário resolve (G12). O código nunca reparte, adapta nem propaga uma divergência — **a qualidade dos grupos é
responsabilidade do usuário**; o agrupador só detecta e bloqueia.

### G5 — Espelhadas contam como iguais
- Instância espelhada é membro da família; os elementos replicados são **espelhados** (posição e, nas famílias
  assimétricas, a própria instância).
- A assinatura é comparada já no referencial espelhado (a ponta inicial de uma é a final da outra).

### G6 — Estados de uma parede
| Estado | Significado | Comportamento |
|---|---|---|
| **Única** | Fora de família, ou grupo **sem repetições** | Tratada como hoje |
| **Mestra** | Referência da família | Onde tudo é editado |
| **Membro** | Cópia válida (assinatura igual à da mestra) | Recebe as edições; não é editada direto |
| **Divergente** | Membro cuja assinatura não bate com a da mestra | **Bloqueia** o grupo inteiro até o usuário resolver (G12) |
| **Desagrupada** | Saiu do grupo | Perde a herança, vira única; os elementos ficam como estão |

### G7 — Mestra
- Padrão: a **primeira parede trabalhada** da família (a primeira que recebeu a 1ª fiada).
- O usuário pode **trocar** a mestra a qualquer momento (só entre membros válidos).

### G8 — O que é replicado (domínios)
| Domínio | Replica? |
|---|---|
| Blocos (todas as fiadas, inclusive cortes de laje/Completar fiadas) | Sim |
| Aço / armaduras (armador de paredes) | Sim |
| Vergas, contravergas e outros elementos detectados pela parede | Sim |
| **Grautes e pilaretes** | **Não** — têm agrupamento próprio entre si, não por parede |
| Elevações | Não — cada parede tem a sua (G14) |

Cada elemento replicado guarda no storage: família, **elemento de origem** na mestra e transformação aplicada.
Assim a próxima replicação **atualiza** o que já existe em vez de apagar e recriar (preserva Ids, tags e cotas).

### G9 — Contrato das ferramentas
Toda ferramenta que mexe em parede (1ª/2ª fiada, edição, edição de nós, completar fiadas, armador, aço horizontal…)
implementa o mesmo contrato e não conhece grupos:

1. **Escopo** — declara as paredes que pretende tocar.
2. **Resultado etiquetado** — devolve o que criou/alterou/apagou, cada item com **parede dona** e **domínio** (G8).
3. **Reprocessar uma parede** — sabe refazer o seu trabalho numa parede avulsa, com as vizinhas como restrição (D5).
   É o que permite a cadeia (G10) chamar a ferramenta de novo onde a replicação pura não serve.

O agrupador recebe o escopo antes (resolve mestras, valida — G12) e o resultado depois (replica, propaga — G10).
Ferramenta nova = implementar o contrato; o agrupador não muda.

### G10 — Propagação em cadeia (a parte crítica)
Edições de fiada mexem nas vizinhas pelos nós; uma vizinha pode ser de outra família ou única. Por isso **não** existe
"editar tudo e atualizar no fim às cegas": a propagação é calculada inteira antes de tocar o Revit.

Algoritmo (sobre dados, no Core):
1. Fila = paredes alteradas pela ferramenta (mestra + vizinhas que ela mexeu).
2. Para cada parede alterada **W**:
   - W é mestra/membro da família **F** → leva as alterações para o referencial de F e replica em **todos** os membros
     de F (com a transformação/espelho de cada um).
   - Em cada membro **M'**, nos nós correspondentes: se a vizinha de M' **não** recebeu a alteração equivalente
     (é única, ou de outra família), ela entra na fila para **reprocessar** (G9.3).
3. Repete até a fila esvaziar. Uma parede nunca é processada duas vezes pela mesma edição (evita laço).
4. Recalcula as assinaturas de tudo que foi tocado. Membro que deixaria de ser igual → a edição **não é aplicada**;
   o resumo mostra quem divergiria e por quê (o usuário resolve antes — G12).

### G11 — Modo de edição
Ao editar uma família:
1. **Abre a elevação vinculada da mestra** (dispensa pintar paredes).
2. **Pina** os elementos replicados dos membros e guarda **quais nós pinamos** (pins do usuário não são tocados).
3. **Filtro de seleção ao vivo** (evento `SelectionChanged`, Revit 2023+): enquanto o modo está aberto, só elementos
   da mestra ficam selecionados — fecha o furo do pin (pinado ainda deixa mudar propriedades). Revit não expõe pela API o
   botão "selecionar elementos fixados"; o filtro substitui.
4. **Janela modeless da colmeia** (G15): cada edição vira uma célula; **OK** aplica a propagação (G10) e **Cancelar**
   descarta.
5. OK ou Cancelar **desfazem os estados**: despinam (só os nossos), soltam o filtro, voltam a vista.
6. **Recuperação**: um registro "edição em andamento" fica no storage do documento; se o Revit cair, na reabertura o
   agrupador limpa pins/filtro e avisa.

Edições na mestra entram na colmeia de duas formas:
- pelas **ferramentas** (resultado etiquetado, G9);
- **manuais** (o usuário arrasta/troca um bloco no Revit) — capturadas pelo `DocumentChanged` filtrado aos elementos
  da mestra.

### G12 — Validação na seleção
- Selecionar um **membro** para editar → leva à **mestra**, com aviso.
- Família com membro **divergente** → aviso **já na seleção** e o comando é **cancelado**: o usuário resolve o grupo
  — **desagrupar** o divergente (vira única) ou **torná-lo um grupo próprio** (outro tipo de grupo no Revit). O aviso
  diz qual membro diverge e por quê (geometria, nó que amarra diferente, interferência) e leva até ele; a correção é
  feita pelo usuário, nunca automaticamente.
- Grupo sem repetições → parede única, sem modo de edição.

### G13 — Calcular fora, aplicar de uma vez
- As ferramentas, dentro do modo de edição, aplicam na **mestra** (o usuário precisa ver o resultado); a replicação e a
  cadeia ficam **pendentes**, calculadas em memória (Core, C# — o gargalo é a API do Revit, não o cálculo; outra
  linguagem só traria interop e atrito com a camada de segurança).
- **OK = Atualizar**: uma transação aplica tudo; um Ctrl+Z desfaz a propagação inteira.
- Cada pendência guarda a **impressão digital** das paredes que leu; no OK, o que mudou por fora é recalculado ou
  recusado com aviso.

### G14 — Elevações
- Toda parede tem a sua elevação (já obrigatório pelo sistema de elevações).
- Orientação: membro espelhado lê do **lado oposto** ao da mestra para ficar idêntico — tratado **depois** do núcleo do
  agrupador (decisão do usuário: primeiro o agrupamento, depois as igualdades de detalhamento).

### G15 — UI: colmeia flutuante
- Janela **WPF nativa**, sem borda e transparente: só os hexágonos aparecem; cliques entre eles passam para o Revit.
  (WebView2 não combina com `AllowsTransparency`; as cores e a tipografia replicam `tema.css`.)
- Janela pertence ao Revit (fica sobre ele, minimiza junto), arrastável pelo centro.
- **Centro**: contador de edições pendentes; **OK**, **Cancelar** e **Sair** são hexágonos colados nele (OK/Cancelar
  esmaecem sem edição; o editor só fecha no Sair).
- Cada edição nasce como célula colada na colmeia; células da **mesma parede/família formam um favo**; a cadeia que
  alcança outra família faz nascer um favo novo encostado no de origem.
- Cor por domínio (fiada, nó, aço, verga, manual); célula vinda da **cadeia** tem contorno tracejado.
- Passar o mouse: detalhe da edição; duplo clique: abre a elevação da parede (clique para desfazer: desligado no editor).
- **Interação (09/12)**, dentro do design system (tints suaves, sem brilho forte): hover cresce 6% com mola, engrossa o
  contorno, clareia, ganha um halo difuso na cor do domínio e **acende o favo inteiro**; pressionado afunda (93%); célula
  nova dá um empurrãozinho nas vizinhas do favo; o contador pula a cada edição; o cartão entra deslizando. **OK** suga as
  células para o contador (da mais perto para a mais longe) e ele pisca teal; **Cancelar** murcha as células de fora
  para dentro e ele pisca vermelho. Prévia dos estados: `agrupador-colmeia-estados.png` (`--png <arquivo> --estados`).
- Cada favo tem um **contorno** no vão entre células: as famílias ficam legíveis mesmo encostadas.
- **Ribbon (09/12)**: o botão do editor é um interruptor. Desligado = três hexágonos vazados, "Edição"; ligado =
  preenchidos com o centro azul, "Editando" (`BotaoDoEditor`); clicar com o editor aberto = Sair. **Bloqueado (cinza)
  até o Agrupador avançado ser ligado no projeto ativo** (`DisponibilidadeDoEditor`, cache por projeto descartado a cada
  mudança): o "Ligar" é quem confere os pré-requisitos, e **o editor confere de novo a cada abertura** (parede sem
  elevação bloqueia, com "Selecionar as paredes sem elevação"). Desligar com o editor aberto é recusado. Ícone novo também no
  Agrupador avançado (parede e cópia com seta de replicação). Gerados em código: `PrototipoColmeia icones <pasta>`
  (`IconesDoAgrupador.cs`); folha de comparação: `agrupador-icones.png`.
- Protótipo: `src/JFSForge.UI/Windows/Colmeia` (`JanelaDaColmeia`, `GradeHexagonal`, `TemaDaColmeia`) e o demo
  `ferramentas/PrototipoColmeia` (`dotnet run` = ao vivo; `--png <arquivo>` = imagem). Prévia: `agrupador-colmeia.png`.


### G16 — Fluxo da parede e a colmeia como guia (decidido 09/12)
- Etapas de uma parede completa, nesta ordem: **fiadas** (1ª/2ª fiada, inclusive edição de nós) → **completar** →
  **compatibilizar** → **armar**. Vale com ou sem agrupador.
- **Estado gravado pelas ferramentas**: ao terminar, cada ferramenta grava no projeto (Extensible Storage, acompanha o
  Ctrl+Z) a etapa feita em cada parede. Projeto antigo começa sem estado até as ferramentas rodarem.
- **Refazer uma etapa reabre todas as seguintes**: fiadas/nós → completar, compatibilizar e armar voltam a pendentes;
  completar → reabre compatibilizar e armar; compatibilizar → reabre armar; armar não reabre nada.
- **Limpar parede zera o fluxo** (nenhuma etapa feita). **Limpar aço volta para a etapa armar** (armar pendente; as
  anteriores continuam feitas).
- **Cores por etapa** (paleta aprovada): fiadas e nós azul `#60A5FA`, completar âmbar `#FBBF24`, compatibilizar rosa
  `#F472B6`, armar violeta `#A78BFA`, manual cinza `#868D9B`. **Teal fica exclusivo do OK**, vermelho do Cancelar.
- **Alerta na colmeia**: no pé de cada hexágono, quatro pontos (cheio = feita, vazado = pendente, na cor da etapa); o
  mouse over diz o que falta ("Falta: completar → compatibilizar → armar"); células de paredes ainda não finalizadas
  ganham um **pulso bem suave**. Sem bloqueio.
- Depois, com tudo funcionando: **UI resumo** com a etapa em que cada parede está parada, onde o usuário pode mudar o
  estado manualmente (quando julgar que a pendência não existe) e acompanhar o desenvolvimento do projeto.
- Depois, com o editor completo: **ferramentas gerais** (ex.: armador geral) com o agrupador ligado processam só um
  representante de cada grupo e o resto vem por replicação (mesma regra de "uma instância por grupo").
- **Implementado (09/12), não validado no Revit**:
  - Core `JFSForge.Core/Fluxo/FluxoDaParede.cs` (`EtapaDaParede`, `DadosDoFluxo`, regras) + 5 testes.
  - `Services/Fluxo/RepositorioDoFluxo` — DataStorage próprio (GUID fixo), JSON por UniqueId da parede; gravado
    dentro da transação de cada ferramenta: 1ª fiada (todas juntas e em sequência), 2ª fiada, edição de nós → fiadas;
    completar → completar; compatibilizador → compatibilizar; armador (cada caso) → armar; Limpar parede → zera;
    limpar armações/Limpar aço horizontal → volta para armar.
  - Editor: a cor da célula vem da etapa da transação; os pontos/pulso/"Falta" vêm do estado gravado. No OK as cópias
    herdam as etapas da referência; no Cancelar o fluxo volta ao estado do começo da rodada.
  - Correção (09/12, 1º teste): duas instâncias do mesmo grupo mexidas na mesma rodada por ferramenta que não refaz
    fiadas (ex.: completar na seleção toda) bloqueavam a cadeia sem saída. Agora vale "a última vence": a outra é
    sobrescrita pela replicação, com aviso na prévia (célula "última vence") e no resumo do OK.
  - Mensagens citam a parede pelo nome da elevação (`NomesDasParedes`); Id só para parede sem elevação.
  - Sem saída nunca (09/12, 2º teste): OK que falha (bloqueio ou erro) pergunta Descartar/Continuar; Cancelar que o Revit
    recusa oferece aceitar como está ou sair; Sair ganhou "Sair sem replicar"; o botão da faixa sai direto (contexto da
    API). Clique com comando do Revit ativo (porta/janela, editar grupo) não roda até Esc: a colmeia avisa "Revit ocupado"
    e não enfileira cliques repetidos.
  - Regra (09/12): porta/janela em parede de grupo só pelo **Editar grupo** do Revit. Abertura posta fora do grupo vira
    célula cinza "Porta/Janela fora do grupo" e bloqueia o OK (diz qual e onde); some sozinha no Ctrl+Z ou quando entra no
    grupo; Cancelar/Descartar apaga as aberturas fora do grupo da rodada. O OK não replica aberturas.
  - Feedback de processamento (09/12): `IndicadorDaColmeia` — janelinha transparente numa thread própria por cima do
    núcleo (a colmeia congela junto com o Revit). OK = luz teal horária com progresso real ("3/7", grupo/parede pelo
    nome da elevação); Cancelar = luz vermelha anti-horária; Revit ocupado = pulso cinza lento passeando pelos hexágonos
    (substituiu o cartão de aviso). Segura cliques no núcleo enquanto aparece. Amostra: PrototipoColmeia --indicador.
  - Editar grupo do Revit com o editor aberto (09/12): ao Concluir, o Revit recria as paredes das outras instâncias (Ids
    novos) e o editor dava "referenced object is not valid". Agora ele relê as paredes, casa antiga→nova pelo eixo e leva
    junto foto, última editada, nós da cadeia e nome da elevação; vira célula "Grupo X editado no Revit". Pendência: o
    vínculo das elevações e o fluxo (G16) gravados pelo Id/UniqueId antigo dessas paredes também se perdem — conferir.
    Validado no Revit em 09/12 (Editar grupo com o editor aberto funcionou).
---

## Em aberto
1. ~~Cancelar com edições já aplicadas~~ — resolvido: opção A (foto em documento em memória), ver fase 3.
2. Limite da cadeia: confirmar antes de aplicar quando alcançar mais de N paredes fora da família?
3. Ordem de chegada das ferramentas ao contrato (sugestão: 1ª/2ª fiada → edição de nós → completar fiadas → armador).
4. Marca de dono para aço e vergas (pré-requisito G2.2).
5. Fontes plano B (detecção por assinatura, mestra/herdeiras manual).

## Fases sugeridas
1. **Núcleo no Core** — ✅ feito (09/12), em `src/JFSForge.Core/Agrupador`, testes em `tests/.../Agrupador`:
   - `DadosDoAgrupador` — o que é gravado (ligado, famílias com a mestra, vínculos replicados, edição em andamento).
   - `AssinaturaDaParede` + `ComparadorDeAssinaturas` — G4/G5, com o motivo de cada divergência para o aviso.
   - `TransformacaoDeMembro` — ponto/direção da mestra para o membro (sentido × espelho).
   - `AvaliadorDeFamilia` — estados (G6), mestra (G7), bloqueio por divergente (G12).
   - `CadeiaDePropagacao` — G10: entra o que a ferramenta mudou (parede + nós), sai o plano (reprocessar, replicar,
     alcance) ou o bloqueio. Ainda falta a parte Revit que executa o plano.
2. **Fonte grupo nativo** + interruptor + pré-requisitos + validação na seleção — ✅ feito (09/12), **não validado no
   Revit**, em `src/JFSForge.Revit/Services/Agrupador` e no botão **Agrupador avançado** (painel Grupos):
   - `RepositorioDoAgrupador` — storage no documento (esquema próprio, GUID fixo).
   - `LeitorDeFamilias` — grupo de modelo com exatamente 1 parede estrutural + portas/janelas = fonte; grupo com outros
     elementos (o "Agrupar elementos" antigo) ou com 0/2+ paredes é ignorado e tratado como paredes únicas. Monta a
     assinatura do modelo real: eixo/aberturas (`LeitorDeParedes`), altura pela caixa, nós pelo grafo com "amarra" pelos
     blocos da 1ª fiada (`DecisaoComNoInvertido.ComoEsta`; sem blocos = desconhecido, não diverge) e **só lajes** (patamar
     travado). Espelhada = lateralidade da parede (direção × `Orientation`). Ordem de trabalho = ElementId do bloco mais
     antigo da 1ª fiada.
   - `PreRequisitosDoAgrupador` — impede ligar se houver parede estrutural sem elevação vinculada; o resto é informação.
   - `PortaoDoAgrupador` — G12 para as ferramentas: divergente cancela com aviso e "ir até"; membro vai para a mestra.
     **Ainda não está ligado em nenhuma ferramenta** (fase 4).
   - `AgrupadorAvancadoCommand` — ligar/desligar, resumo das famílias, divergentes com o motivo, definir a mestra.
   - Validado pelo usuário no Revit em 09/12 (detecção, espelhadas, pré-requisitos, divergências, mestra, liga/desliga).
     O sentido relativo é deduzido pela assinatura (o mesmo, se bater; senão o inverso).
3. **Editor de grupos** + **colmeia** — ✅ feito (09/12), revisto no mesmo dia após os testes do usuário ("leve e
   rápido, melhor que grupos do Revit"); a versão revista **não foi validada no Revit**. Botão **Edição** do painel
   Grupos (`EditarGrupoCommand`) → `SessaoDeEdicao`.
   - **Não há mestra** (decisão 09/12): qualquer instância de qualquer grupo é editável, com qualquer ferramenta. No OK,
     cada grupo alterado é replicado a partir da instância **editada por último** na rodada (**a última vence**: se
     duas instâncias do mesmo grupo mudaram, a edição da outra é sobrescrita). Core: `FamiliaAvaliada.ComReferencia`.
     A "mestra" do Core (G7) virou só a referência interna das mensagens de divergência; o "Definir a mestra" saiu do
     painel e o portão não redireciona mais membros. Nada é pinado nem filtrado da seleção.
   - **Rodadas**: o editor fica aberto até o **Sair** (hexágono no núcleo). OK replica e Cancelar restaura; os dois
     zeram a colmeia, releem os grupos e tiram a foto de novo. Sair com edições pendentes pergunta: aplicar e sair,
     descartar e sair, ou continuar editando.
   - Vale para todos os grupos ao mesmo tempo; grupos com divergente ficam fora (aviso com "Editar os outros grupos" /
     "Ir até as paredes divergentes").
   - Nada abre sozinho: cada célula mostra o **nome da elevação** da parede editada (cortado com "…", inteiro no cartão)
     e o **duplo clique** abre essa elevação. Uma célula por parede tocada na transação; bloco criado é da parede de
     grupo com o eixo mais perto (até 30 cm).
   - Cancelar = **opção A** (decidida 09/12): `FotoDosGrupos` copia os blocos de todas as paredes dos grupos e das
     vizinhas encostadas (todas as fiadas) para um documento em memória, com impressão digital de cada um; no Cancelar,
     numa transação: apaga o que nasceu, devolve da cópia o que foi alterado/apagado (Ids novos — sem efeito no
     processo), volta nível e posição. Em projeto grande a foto de cada rodada pode pesar: medir no teste.
   - OK = `ReplicadorDeFamilia`: apaga os blocos das outras instâncias e copia os da referência (normal: copiar + mover
     + girar; espelhado: `MirrorElements` no plano da referência + mover + girar). Uma transação.
   - `RecuperacaoDaEdicao` (registro `EdicaoEmAndamento`) ficou só para projetos gravados pela 1ª versão, que pinava.
   - Clique para desfazer uma célula: desligado por ora.
   - Limites desta fase: só blocos (aço/vergas sem marca de dono); a cadeia (G10) ainda não roda no OK — vizinhas das
     instâncias não são reprocessadas (fase 4, com o contrato das ferramentas; `CadeiaDePropagacao` ainda pensa em
     mestra e precisa ser revista para "qualquer instância").
4. **Contrato** nas ferramentas, uma por vez. Decisões de 09/12:
   - **Ferramenta numa parede de grupo com o editor fechado → o editor abre sozinho**: antes de a ferramenta mexer, o
     portão abre o editor (tira a foto) e a edição já nasce como célula; OK/Cancelar como sempre. Edição manual (sem
     ferramenta) fora do editor continua sem replicar.
   - **Cadeia automática com prévia**: assim que a edição é detectada, as paredes que a cadeia vai alcançar (vizinhas
     das outras instâncias nos nós mudados) aparecem na colmeia como células tracejadas; no OK o nó delas é refeito
     junto — tudo calculado antes e aplicado numa transação. `CadeiaDePropagacao` precisa ser revista para partir de
     qualquer instância (hoje parte da mestra).
   - **Aço e vergas com marca de dono**: o Armador grava em cada barra/verga (Extensible Storage) a parede dona; o
     replicador copia e transforma só as marcadas. Barra que atravessa nó fica com a parede onde nasceu. Projeto
     antigo: rodar o Armador de novo marca.
   - **Ordem (09/12): fiadas primeiro** — 1ª/2ª fiada → edição de nós → completar fiadas → armador (com a marca de
     dono), uma por vez, cada uma validada antes da próxima.
   - **Uma instância por grupo (09/12)**: quando uma ferramenta recebe várias instâncias do mesmo grupo (seleção grande,
     "pela ordem", "pela parede inicial"), o portão deixa passar só a primeira de cada grupo (na ordem da ferramenta) e
     tira as outras; elas recebem o resultado no OK por replicação, e as vizinhas delas são refeitas pela cadeia.
   - **Implementado para fiadas (09/12), não validado no Revit**:
     - `PortaoDoAgrupador.ResolverParaFiadas` nos botões de 1ª (todas juntas, pela ordem, pela parede inicial), 2ª e
       edição de nós: bloqueia divergente, deixa uma parede por grupo (pergunta antes; edição de nós não filtra, o nó
       tem duas paredes) e abre o editor antes da ferramenta mexer.
     - Cadeia: o editor rebaseia cada grupo na última instância editada (`ComReferencia`) e planeja com
       `CadeiaDePropagacao` (teste `QualquerInstanciaComoReferencia_CadeiaParteDela`). Fiadas refeitas mexem em todos os
       nós da parede; outras etapas não atravessam nós. A prévia mostra as paredes que serão refeitas como células
       tracejadas; cadeia bloqueada vira célula cinza e o OK recusa.
     - OK (um TransactionGroup): replica os grupos editados → refaz cada parede da cadeia com `EdicaoDeParede`
       (1ª, e 2ª se ela já tinha), grava a etapa fiadas e replica o grupo dela, se tiver.
     - Limites: completar ainda não alimenta a cadeia (fiadas de cima nos nós); a parede da cadeia é refeita inteira (não
       só no nó), com as vizinhas fixas (D5).
5. Elevações dos espelhados; fontes plano B.

## Uma parede por grupo em todas as ferramentas da modulação (10/12/2026)
- Decisão do usuário: com o agrupador ligado, as ferramentas da modulação se comportam como a 1ª e a 2ª fiada — rodam
  **uma parede por grupo** e as outras recebem a mudança pela replicação no OK do editor de grupos (o OK copia os blocos
  de todas as fiadas e o aço horizontal). Ferramentas gerais (modelo inteiro) também: economiza processamento e o
  resultado é o mesmo.
- Passam pelo `PortaoDoAgrupador.ResolverParaFiadas` (mesmo aviso "Uma parede por grupo", lista limitada a 15 nomes;
  abre o editor de grupos antes de mexer): 1ª fiada, 2ª fiada, edição de nós (sem reduzir), **Completar fiadas**,
  **Compatibilizar blocos** e **Armador de Paredes** (Aço Horizontal Geral e Seleção, no "Processar": junta as paredes
  de todos os casos e tira as repetidas; cancelar não arma nada).
- **Fora**: grauteador de pilaretes e Grautear pelo CAD — processo totalmente separado, não entram nesse conjunto.

## Cadeia pelos grupos — quem passa nas cópias (10/12)

No lançamento da 1ª (e 1ª+2ª) com "uma por grupo", as outras paredes do grupo ficam de fora e depois recebem a cópia dos
blocos do representante. Por isso, nos nós delas com outras paredes do cálculo, quem passa **não** é decidido pelas regras
nem pela otimização: a cópia passa onde o representante passou (posição mapeada pelo sentido, como na replicação).
Os nós do representante que originaram essas decisões também ficam fixos. Se um nó for de cópia e de representante ao
mesmo tempo, vale a cópia (os blocos dela não mudam). Código: `DecisoesDasCopias` (Core, 2 cálculos: livre e com os nós
fixos) e `PortaoDoAgrupador.CopiasDosRepresentantes`. A cópia vence também os blocos antigos dela (vão ser substituídos).

### Revisão 10/12 (noite) — um grupo por vez, olhando os nós de todas as paredes do grupo

Regra do usuário: chega na parede, verifica os nós; é grupo? já está modulado? então respeita essa modulação.
- Os grupos são resolvidos **um por vez**, na ordem da seleção. Para cada grupo entram os nós de **todas** as paredes dele
  (representante e cópias, levados à posição no representante). Se do outro lado a parede já está modulada — blocos de
  parede que não vai ser refeita, ou grupo já resolvido antes neste lançamento —, o grupo respeita. Sem exigência, vale o
  1º cálculo (regras + otimização). O grupo resolvido passa a contar como modulado para os próximos.
- Exigências opostas em nós gêmeos do mesmo grupo não têm solução: vale a primeira e sai aviso no relatório.
- As cópias entram no cálculo como vizinhas (para os nós delas existirem) e os blocos antigos delas não contam.
- OK do editor (cadeia): ao refazer uma cópia, refaz 1ª e 2ª se alguma parede do grupo tem a 2ª (antes refazia só a 1ª e
  a replicação apagava a 2ª do grupo — caso do Grupo 7 / PAR50 no TIPO TORREC).

### 1ª + 2ª automático e fim da cadeia automática (10/12, noite)

- **Botão "1ª + 2ª automático"** (no lugar do antigo split "1ª Fiada"; `LancamentoAutomatico`): grupos primeiro, dos mais
  numerosos para os menores (empate: ordem da seleção), depois as paredes sem grupo. Cada parede é lançada com 1ª + 2ª
  seguindo os blocos em volta dela **e das cópias do grupo** (as cópias entram como vizinhas; os blocos antigos delas não
  contam) e o grupo é replicado na hora — a próxima parede já encontra tudo no modelo (D5). Sem editor de grupos.
- **Cadeia do OK só avisa**: não refaz mais vizinhas (criava 1ª fiada em paredes não pedidas e replicava grupos a partir de
  cópias). A célula da prévia diz "Pode ficar desencontrada"; o relatório do OK lista as paredes e nós.
- **Botão "2ª Fiada"** (revisto 11/12): sempre recria a 2ª a partir da 1ª do modelo, mesmo já tendo 2ª, sem perguntar.
- `SessaoDeEdicao.RefazerPelaCadeia` ficou sem uso (mantido por enquanto).
- **"Pela parede inicial" e "pela ordem"** (10/12, noite) passaram a usar a mesma lógica do automático: uma parede por
  grupo na ordem escolhida, cópias como vizinhas, replicação na hora e, com a 2ª, cada parede sai com 1ª + 2ª antes de
  replicar. Só a ordem continua sendo do usuário. Sem editor de grupos.
