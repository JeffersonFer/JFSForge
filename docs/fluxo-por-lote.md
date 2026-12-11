# Fluxo por lote na colmeia (spec, 11/12 — para revisão, ainda sem código)

## Por quê
O "1ª + 2ª automático" com replicação na hora funcionou bem (TIPO TORREC, 10/12). Com muitas paredes, o trabalho natural é
repetir a sequência **fiadas → completar → compatibilizar → armar** nos mesmos grupos; o que quebrava o fluxo era
reselecionar os grupos e replicar à mão a cada etapa. O lote guarda a seleção e cada etapa processa os representantes e
replica na hora. Os botões da faixa continuam iguais, para casos isolados.

## Regras (decididas com o usuário)
1. **Nascimento** — o lote sempre nasce num lançamento de fiadas com replicação na hora: pelos botões de lançamento
   (automático, pela parede inicial, pela ordem) ou pelo editor (colmeia). Começando pelo editor, a 1ª etapa é lançar as
   fiadas, e esse lançamento cria o lote.
2. **Conteúdo** — as paredes do lançamento: um representante por grupo (na ordem em que foram processados) com as cópias
   de cada um, e as paredes sem grupo.
3. **Um lote de cada vez** — um lançamento novo substitui o lote atual.
4. **Não é salvo** — vive só na memória; edições à mão no meio do caminho o inviabilizariam num outro dia.
5. **Fim** — o que vier primeiro: armar feito em todas as paredes do lote, ou a colmeia fechada.
6. **Painel dentro da colmeia** — a colmeia ganha os botões **Completar**, **Compatibilizar** e **Armar** do lote; os
   hexágonos das paredes do lote mostram o andamento com os pontos das etapas (G16) e o pulso nas pendentes.
7. **Liberação rápida** — as etapas estão sempre clicáveis; a colmeia mostra o que ainda está pendente na etapa anterior
   (sem bloquear).
8. **Cada etapa** roda só nos representantes do lote e das paredes sem grupo, **replica na hora** nas cópias e grava a
   etapa feita em todas as paredes (as cópias herdam do representante):
   - **Completar** — abre a tela de configurações uma vez; o ajuste vale para o lote inteiro.
   - **Compatibilizar** — roda direto no lote.
   - **Armar** — abre o armador filtrado só com os representantes do lote para ajustar os casos; ao gerar, replica.
9. **Refazer uma etapa reabre as seguintes** (regra do G16, sem mudança).

## Decidido na revisão (11/12)
- **Etapa refeita** refaz o lote inteiro, sem perguntar parede por parede (as seguintes voltam a pendentes).
- **Fechar a colmeia com lote em andamento** pede confirmação ("O lote vai acabar. Fechar mesmo?").
- **Edição à mão**: o botão **2ª Fiada** sempre recria a 2ª a partir da 1ª que está no modelo, mesmo já tendo 2ª (a 1ª
  pode ter sido editada à mão) — já implementado.
- **Editar 1ª fiada (botão na colmeia)**: é a única porta de edição à mão dentro do fluxo. Ao entrar, oculta
  temporariamente na vista tudo o que não é do lote; você edita a 1ª das paredes do lote; ao concluir, o grupo de cada
  parede editada é replicado e a 2ª é recriada a partir da 1ª (proposta: no mesmo concluir).
- **Edição fora desse botão é ignorada**: a etapa seguinte do lote replica por cima, e o hexágono da parede fica com o
  aviso "edição ignorada".

### Detalhes do Editar 1ª fiada (confirmados 11/12)
- Concluir a edição = replica os grupos das paredes editadas **e** recria a 2ª delas (e das cópias, pela replicação); as
  etapas seguintes dessas paredes voltam a pendentes.
- Durante a edição os botões das etapas ficam desligados; sair sem concluir desfaz a edição.
- O ocultar usa o isolamento temporário da vista ativa (some ao sair, não muda o modelo).

## Base no código (para quando for implementar)
- `LancamentoAutomatico` (ordem, cópias, `ReplicarNaHora`) e `PrimeiraFiadaEmSequencia` (já replicam na hora).
- Colmeia: `SessaoDeEdicao`, `JanelaDaColmeia`; fluxo: `RepositorioDoFluxo` (G16).
- Ferramentas: `CompletarFiadasCommand`, `CompatibilizadorBlocos`, `ArmadorDeParedesHandler` (hoje passam pelo
  `PortaoDoAgrupador.ResolverParaFiadas`, que abre o editor — no lote isso vira replicação na hora).

## Observação do usuário (11/12)
Na prática só a etapa de **fiadas** recebe edições à mão; completar, compatibilizar e armar vão uma atrás da outra. Então o
"Editar 1ª fiada" é o único modo de edição do lote, usado entre o lançamento e o completar; as outras etapas não precisam de
modo de edição próprio.

## Implementado (11/12) — não validado no Revit
- `SessaoDoLote` (Services/Agrupador): o lote nasce no fim do "1ª + 2ª automático", "pela parede inicial" e "pela ordem"
  (não nasce com o editor de grupos aberto — aviso). Colmeia em `ModoLote`: núcleo = nº de paredes; em volta, no sentido
  horário a partir do alto: **Editar 1ª**, **Completar**, **Compatib.**, **Armar**, **1ª + 2ª** (refazer); **Sair** à
  esquerda. Células = representantes e paredes sem grupo, com os pontos das etapas. Botão de etapa com algo pendente antes
  dele fica esmaecido, e a dica diz quantas paredes faltam (não bloqueia).
- Etapas: Completar (`CompletarFiadasCommand.Completar`, abre os cards uma vez) e Compatibilizar
  (`CompatibilizadorBlocos.Compatibilizar`) nos representantes, depois `ReplicarNaHora` por grupo. Armar abre o armador
  só com os representantes (`ArmadorDeParedes.AbrirParaLote`); ao processar, o handler pula o portão e chama
  `SessaoDoLote.DepoisDeArmar`, que replica. 1ª + 2ª relança o lote na mesma ordem.
- Editar 1ª: isola temporariamente na vista ativa as paredes processadas e os blocos delas; clicar de novo conclui —
  recria a 2ª de todas a partir da 1ª, marca fiadas, replica todos os grupos e desliga o isolamento. Outras etapas ficam
  recusadas durante a edição.
- Sair pergunta "O lote vai acabar. Fechar mesmo?". O lote acaba também ao armar tudo (aviso) e ao fechar o projeto.

## Pendente
- **Editor → lançamento**: começar o lote pelo editor de grupos (botão de lançar fiadas na colmeia do editor).
- **Edição fora do "Editar 1ª" ignorada com aviso no hexágono**: hoje não há monitoramento; a próxima etapa replica por
  cima das cópias, mas edição num representante fora do modo não é detectada.
- **Sair durante a edição** não desfaz a edição (fica como está, sem replicar) — a spec pedia desfazer.
- Concluir a edição recria a 2ª de todas as paredes do lote (não só das editadas).

## Ajustes depois do 1º teste (11/12)
- Duplo clique num hexágono do lote abre a elevação da parede; hexágonos em ordem alfabética do nome da elevação (PAR2
  antes de PAR10).
- **2ª fiada com portas e janelas** tinha piorado: os lançamentos novos geravam 1ª + 2ª parede por parede, e cada 2ª saía
  sem as vizinhas prontas. Voltou ao esquema que ficou ótimo no fluxo antigo — 1ª parede por parede (com replicação na hora)
  e, no fim, a **2ª de todas juntas** (`RelancamentoDasFiadas.SegundaSobreAsLancadas`), com os grupos replicados de novo para
  as cópias levarem a 2ª (`LancamentoAutomatico.SegundaDeTodasEReplicar`). Vale no automático, pela parede inicial, pela
  ordem, no "1ª + 2ª" do lote e no concluir do "Editar 1ª".
- **Próximo passo pulsando**: o botão da próxima etapa ganha um brilho pulsante no tom dela (concluir a edição, se aberta;
  senão a primeira etapa que falta no lote: Completar → Compatib. → Armar). `JanelaDaColmeia.DestacarEtapa`.
- **Feedback de processamento**: o mesmo indicador do editor de grupos sobre o núcleo — "aguardando" ao clicar até o
  Revit atender; "aplicando" com contador e linha (1ª por parede, 2ª de todas, replicando grupo X) durante as etapas.
- **Editar 1ª: blocos sumiam** — o bloco é modelo genérico com enrijecedores estruturais aninhados compartilhados (elementos à parte); o isolamento agora inclui os subcomponentes, em todos os níveis.
